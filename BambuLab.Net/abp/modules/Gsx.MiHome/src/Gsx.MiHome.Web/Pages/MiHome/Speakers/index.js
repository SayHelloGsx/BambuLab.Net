(function () {
    function init(appEl) {
        const l = abp.localization.getResource('MiHome');
    const initialAccountId = appEl.dataset.initialAccountId || '';
    const canUpdate = appEl.dataset.canUpdate === 'true';
    const canDelete = appEl.dataset.canDelete === 'true';
    const canSpeak = appEl.dataset.canSpeak === 'true';

    const speakModal = new bootstrap.Modal(document.getElementById('SpeakTestModal'));
    const editModal = new bootstrap.Modal(document.getElementById('EditSpeakerModal'));

    let speakersCache = [];

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    async function loadAccountSelect() {
        const selectEl = document.getElementById('SyncMiAccountSelect');
        if (!selectEl) return;

        try {
            const res = await abp.ajax({
                url: '/api/mihome/accounts?maxResultCount=100',
                type: 'GET'
            });
            const items = res.items || [];
            selectEl.innerHTML = `<option value="">${escapeHtml(l('Speakers:SelectAccountPlaceholder'))}</option>` +
                items.map(acc => {
                    const label = `${acc.displayName} (${acc.xiaomiUserId})`;
                    return `<option value="${escapeHtml(acc.id)}">${escapeHtml(label)}</option>`;
                }).join('');

            if (initialAccountId && items.some(x => x.id.toLowerCase() === initialAccountId.toLowerCase())) {
                selectEl.value = items.find(x => x.id.toLowerCase() === initialAccountId.toLowerCase()).id;
            } else if (items.length === 1) {
                selectEl.value = items[0].id;
            }
        } catch {
            // Ignore if user only has Speakers permission without Accounts list permission
        }
    }

    async function loadSpeakers() {
        const tbody = document.getElementById('MiSpeakersTableBody');
        const searchInput = document.getElementById('MiSpeakerSearchInput');
        const filter = searchInput ? searchInput.value.trim() : '';
        const query = filter ? `&filter=${encodeURIComponent(filter)}` : '';

        try {
            const res = await abp.ajax({
                url: `/api/mihome/speakers?maxResultCount=200${query}`,
                type: 'GET'
            });

            speakersCache = res.items || [];

            if (speakersCache.length === 0) {
                tbody.innerHTML = `<tr><td colspan="7"><div class="mihome-empty-state"><strong>${escapeHtml(l('Speakers:EmptyTitle'))}</strong><p class="text-muted mb-0 mt-1">${escapeHtml(l('Speakers:EmptyHint'))}</p></div></td></tr>`;
                return;
            }

            tbody.innerHTML = speakersCache.map(sp => {
                const onlinePill = sp.isOnline
                    ? `<span class="mihome-pill mihome-pill-online"><span class="mihome-dot"></span>${escapeHtml(l('Common:Online'))}</span>`
                    : `<span class="mihome-pill"><span class="mihome-dot"></span>${escapeHtml(l('Common:Offline'))}</span>`;

                const enabledCell = canUpdate
                    ? `<div class="form-check form-switch mb-0">
                           <input class="form-check-input toggle-speaker-enabled" type="checkbox" data-id="${escapeHtml(sp.id)}" ${sp.isEnabled ? 'checked' : ''} />
                       </div>`
                    : (sp.isEnabled ? escapeHtml(l('Common:Enabled')) : escapeHtml(l('Common:Disabled')));

                const actions = [];
                if (canSpeak) {
                    actions.push(`<button type="button" class="btn btn-sm btn-outline-secondary me-1 btn-test-speak" data-id="${escapeHtml(sp.id)}">${escapeHtml(l('Speakers:BtnTestSpeak'))}</button>`);
                }
                if (canUpdate) {
                    actions.push(`<button type="button" class="btn btn-sm btn-outline-secondary me-1 btn-edit-speaker" data-id="${escapeHtml(sp.id)}">${escapeHtml(l('Speakers:BtnEdit'))}</button>`);
                }
                if (canDelete) {
                    actions.push(`<button type="button" class="btn btn-sm btn-outline-danger btn-delete-speaker" data-id="${escapeHtml(sp.id)}">${escapeHtml(l('Common:Delete'))}</button>`);
                }

                return `<tr>
                    <td>
                        <div class="fw-semibold">${escapeHtml(sp.name)}</div>
                        ${sp.accountDisplayName ? `<div class="small text-muted">${escapeHtml(sp.accountDisplayName)}</div>` : ''}
                    </td>
                    <td class="mihome-mono small">${escapeHtml(sp.model)}</td>
                    <td class="mihome-mono small">${escapeHtml(sp.did)}</td>
                    <td><span class="mihome-pill mihome-mono">SIID ${sp.ttsSiid} / AIID ${sp.ttsAiid}</span></td>
                    <td>${onlinePill}</td>
                    <td>${enabledCell}</td>
                    <td class="text-end">${actions.join('')}</td>
                </tr>`;
            }).join('');
        } catch {
            tbody.innerHTML = `<tr><td colspan="7" class="text-danger">${escapeHtml(l('Common:LoadFailedRetry'))}</td></tr>`;
        }
    }

    const syncBtn = document.getElementById('BtnSyncSpeakersFromCloud');
    if (syncBtn) {
        syncBtn.addEventListener('click', async () => {
            const selectEl = document.getElementById('SyncMiAccountSelect');
            const accountId = selectEl ? selectEl.value : '';
            if (!accountId) {
                abp.notify.warn(l('Speakers:SelectAccountPlaceholder'));
                return;
            }

            const includeAll = document.getElementById('CheckIncludeAllDevices').checked;
            syncBtn.disabled = true;
            try {
                const res = await abp.ajax({
                    url: '/api/mihome/speakers/sync',
                    type: 'POST',
                    data: JSON.stringify({
                        accountId: accountId,
                        includeAllDevices: includeAll
                    })
                });
                abp.notify.success(l('Speakers:NotifySynced', res.addedCount, res.updatedCount, res.totalCloudDevices));
                await loadSpeakers();
            } finally {
                syncBtn.disabled = false;
            }
        });
    }

    document.getElementById('BtnRefreshSpeakers').addEventListener('click', () => loadSpeakers());

    let searchDebounce = null;
    document.getElementById('MiSpeakerSearchInput').addEventListener('input', () => {
        clearTimeout(searchDebounce);
        searchDebounce = setTimeout(() => loadSpeakers(), 280);
    });

    document.getElementById('MiSpeakersTableBody').addEventListener('change', async e => {
        if (e.target && e.target.classList.contains('toggle-speaker-enabled')) {
            const sp = speakersCache.find(x => x.id === e.target.dataset.id);
            if (!sp) return;

            e.target.disabled = true;
            try {
                const updated = await abp.ajax({
                    url: `/api/mihome/speakers/${sp.id}`,
                    type: 'PUT',
                    data: JSON.stringify({
                        name: sp.name,
                        ttsSiid: sp.ttsSiid,
                        ttsAiid: sp.ttsAiid,
                        isEnabled: e.target.checked,
                        concurrencyStamp: sp.concurrencyStamp
                    })
                });
                Object.assign(sp, updated);
                abp.notify.success(l('Speakers:NotifySaved'));
            } catch {
                e.target.checked = sp.isEnabled;
            } finally {
                e.target.disabled = false;
            }
        }
    });

    document.getElementById('MiSpeakersTableBody').addEventListener('click', async e => {
        const speakBtn = e.target.closest('.btn-test-speak');
        if (speakBtn) {
            const sp = speakersCache.find(x => x.id === speakBtn.dataset.id);
            if (!sp) return;
            document.getElementById('SpeakSpeakerId').value = sp.id;
            document.getElementById('SpeakSpeakerName').value = sp.name;
            document.getElementById('SpeakTestModalTitle').textContent = l('Speakers:SpeakModalTitle', sp.name);
            speakModal.show();
            return;
        }

        const editBtn = e.target.closest('.btn-edit-speaker');
        if (editBtn) {
            const sp = speakersCache.find(x => x.id === editBtn.dataset.id);
            if (!sp) return;
            document.getElementById('EditSpeakerId').value = sp.id;
            document.getElementById('EditSpeakerStamp').value = sp.concurrencyStamp;
            document.getElementById('EditSpeakerName').value = sp.name;
            document.getElementById('EditSpeakerSiid').value = sp.ttsSiid;
            document.getElementById('EditSpeakerAiid').value = sp.ttsAiid;
            document.getElementById('EditSpeakerEnabled').checked = sp.isEnabled;
            document.getElementById('EditSpeakerModalTitle').textContent = l('Speakers:EditModalTitle', sp.name);
            editModal.show();
            return;
        }

        const delBtn = e.target.closest('.btn-delete-speaker');
        if (delBtn) {
            const sp = speakersCache.find(x => x.id === delBtn.dataset.id);
            if (!sp) return;
            const confirmed = await abp.message.confirm(l('Speakers:ConfirmDelete', sp.name));
            if (!confirmed) return;

            await abp.ajax({
                url: `/api/mihome/speakers/${sp.id}`,
                type: 'DELETE'
            });
            abp.notify.success(l('Speakers:NotifyDeleted'));
            await loadSpeakers();
        }
    });

    document.getElementById('SpeakTestForm').addEventListener('submit', async e => {
        e.preventDefault();
        const speakerId = document.getElementById('SpeakSpeakerId').value;
        const speakerName = document.getElementById('SpeakSpeakerName').value;
        const text = document.getElementById('SpeakTextInput').value.trim();
        if (!text) return;

        const btn = document.getElementById('BtnConfirmSpeak');
        btn.disabled = true;
        try {
            await abp.ajax({
                url: `/api/mihome/speakers/${speakerId}/speak`,
                type: 'POST',
                data: JSON.stringify({ text })
            });
            speakModal.hide();
            abp.notify.success(l('Speakers:NotifySpeechSent', speakerName));
        } finally {
            btn.disabled = false;
        }
    });

    document.getElementById('EditSpeakerForm').addEventListener('submit', async e => {
        e.preventDefault();
        const id = document.getElementById('EditSpeakerId').value;
        const stamp = document.getElementById('EditSpeakerStamp').value;
        const name = document.getElementById('EditSpeakerName').value.trim();
        const ttsSiid = Number(document.getElementById('EditSpeakerSiid').value);
        const ttsAiid = Number(document.getElementById('EditSpeakerAiid').value);
        const isEnabled = document.getElementById('EditSpeakerEnabled').checked;

        const btn = document.getElementById('BtnSaveSpeaker');
        btn.disabled = true;
        try {
            await abp.ajax({
                url: `/api/mihome/speakers/${id}`,
                type: 'PUT',
                data: JSON.stringify({
                    name,
                    ttsSiid,
                    ttsAiid,
                    isEnabled,
                    concurrencyStamp: stamp
                })
            });
            editModal.hide();
            abp.notify.success(l('Speakers:NotifySaved'));
            await loadSpeakers();
        } finally {
            btn.disabled = false;
        }
    });

    loadAccountSelect();
    loadSpeakers();
    }

    const appEl = document.getElementById('MiHomeSpeakersApp');
    if (appEl) {
        init(appEl);
    }
})();
