(function () {
    function init(appEl) {
        const l = abp.localization.getResource('MiHome');
    const canUpdate = appEl.dataset.canUpdate === 'true';
    const canDelete = appEl.dataset.canDelete === 'true';
    const canSync = appEl.dataset.canSync === 'true';

    const modalEl = document.getElementById('BindMiAccountModal');
    const bsModal = new bootstrap.Modal(modalEl);

    let accountsCache = [];
    let pollGeneration = 0;
    let countdownTimer = null;

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    function stopQrTimers() {
        pollGeneration++;
        if (countdownTimer) {
            clearInterval(countdownTimer);
            countdownTimer = null;
        }
    }

    async function loadAccounts() {
        const tbody = document.getElementById('MiAccountsTableBody');
        const searchInput = document.getElementById('MiAccountSearchInput');
        const filter = searchInput ? searchInput.value.trim() : '';
        const query = filter ? `&filter=${encodeURIComponent(filter)}` : '';

        try {
            const res = await abp.ajax({
                url: `/api/mihome/accounts?maxResultCount=100${query}`,
                type: 'GET'
            });

            accountsCache = res.items || [];

            if (accountsCache.length === 0) {
                tbody.innerHTML = `<tr><td colspan="6"><div class="mihome-empty-state"><strong>${escapeHtml(l('Accounts:EmptyTitle'))}</strong><p class="text-muted mb-0 mt-1">${escapeHtml(l('Accounts:EmptyHint'))}</p></div></td></tr>`;
                return;
            }

            tbody.innerHTML = accountsCache.map(acc => {
                const methodText = acc.loginMethod === 2 ? l('Accounts:MethodManualToken') : l('Accounts:MethodQrCode');
                const statusPill = acc.hasValidSession
                    ? `<span class="mihome-pill mihome-pill-online"><span class="mihome-dot"></span>${escapeHtml(l('Accounts:SessionValid'))}</span>`
                    : `<span class="mihome-pill mihome-pill-warn"><span class="mihome-dot"></span>${escapeHtml(l('Accounts:SessionExpired'))}</span>`;
                const expText = acc.tokenExpiresAtUtc
                    ? new Date(acc.tokenExpiresAtUtc).toLocaleString()
                    : '-';

                const actions = [];
                if (canSync) {
                    actions.push(`<a class="btn btn-sm btn-outline-secondary me-1" href="/MiHome/Speakers?accountId=${encodeURIComponent(acc.id)}">${escapeHtml(l('Accounts:BtnSyncSpeakers'))}</a>`);
                }
                if (canUpdate) {
                    actions.push(`<button type="button" class="btn btn-sm btn-outline-secondary me-1 btn-relogin-mi" data-id="${escapeHtml(acc.id)}">${escapeHtml(l('Accounts:BtnRelogin'))}</button>`);
                }
                if (canDelete) {
                    actions.push(`<button type="button" class="btn btn-sm btn-outline-danger btn-delete-mi" data-id="${escapeHtml(acc.id)}">${escapeHtml(l('Common:Delete'))}</button>`);
                }

                return `<tr>
                    <td class="fw-semibold">${escapeHtml(acc.displayName)}</td>
                    <td class="mihome-mono">${escapeHtml(acc.xiaomiUserId)}</td>
                    <td>${escapeHtml(methodText)}</td>
                    <td>${statusPill}</td>
                    <td class="mihome-mono small text-muted">${escapeHtml(expText)}</td>
                    <td class="text-end">${actions.join('')}</td>
                </tr>`;
            }).join('');
        } catch {
            tbody.innerHTML = `<tr><td colspan="6" class="text-danger">${escapeHtml(l('Common:LoadFailedRetry'))}</td></tr>`;
        }
    }

    async function startQrFlow() {
        stopQrTimers();
        const myGen = pollGeneration;

        const imgEl = document.getElementById('MiQrImage');
        const spinnerEl = document.getElementById('MiQrSpinner');
        const statusEl = document.getElementById('MiQrStatusText');

        imgEl.classList.add('d-none');
        spinnerEl.classList.remove('d-none');
        statusEl.textContent = l('Accounts:QrLoading');

        let ticket;
        try {
            ticket = await abp.ajax({
                url: '/api/mihome/accounts/qr-login/start',
                type: 'POST'
            });
        } catch (err) {
            if (myGen !== pollGeneration) return;
            spinnerEl.classList.add('d-none');
            statusEl.textContent = (err && err.message) || l('Accounts:QrExpiredPrompt');
            return;
        }

        if (myGen !== pollGeneration) return;

        imgEl.src = ticket.qrImageUrl;
        imgEl.classList.remove('d-none');
        spinnerEl.classList.add('d-none');

        const expiresMs = ticket.expiresAtUtc
            ? new Date(ticket.expiresAtUtc).getTime()
            : (Date.now() + (ticket.timeoutSeconds || 120) * 1000);

        const updateCountdown = () => {
            const leftSec = Math.max(0, Math.floor((expiresMs - Date.now()) / 1000));
            if (leftSec <= 0) {
                statusEl.textContent = l('Accounts:QrExpiredPrompt');
                stopQrTimers();
            } else {
                statusEl.textContent = l('Accounts:QrWaitingConfirm', leftSec);
            }
        };
        updateCountdown();
        countdownTimer = setInterval(updateCountdown, 1000);

        while (myGen === pollGeneration && Date.now() < expiresMs) {
            try {
                const targetId = document.getElementById('TargetMiAccountId').value || null;
                const targetStamp = document.getElementById('TargetMiAccountStamp').value || null;
                const displayName = document.getElementById('MiAccountDisplayName').value.trim() || null;

                const pollRes = await abp.ajax({
                    url: '/api/mihome/accounts/qr-login/poll',
                    type: 'POST',
                    abpHandleError: false,
                    data: JSON.stringify({
                        ticketId: ticket.ticketId,
                        displayName: displayName,
                        targetAccountId: targetId,
                        concurrencyStamp: targetStamp
                    })
                });

                if (myGen !== pollGeneration) return;

                if (pollRes.status === 1) {
                    stopQrTimers();
                    bsModal.hide();
                    abp.notify.success(targetId ? l('Accounts:NotifyUpdated') : l('Accounts:NotifyBound'));
                    await loadAccounts();
                    return;
                }

                if (pollRes.status === 2 || pollRes.status === 3) {
                    stopQrTimers();
                    statusEl.textContent = pollRes.errorMessage || l('Accounts:QrExpiredPrompt');
                    return;
                }
            } catch {
                if (myGen !== pollGeneration) return;
                await new Promise(r => setTimeout(r, 2000));
            }
        }
    }

    function openBindModal(existingAccount) {
        document.getElementById('ManualMiTokenForm').reset();
        const tabQr = bootstrap.Tab.getOrCreateInstance(document.getElementById('TabBtnQrLogin'));
        tabQr.show();

        if (existingAccount) {
            document.getElementById('BindMiAccountModalTitle').textContent = l('Accounts:ReloginModalTitle', existingAccount.displayName);
            document.getElementById('TargetMiAccountId').value = existingAccount.id;
            document.getElementById('TargetMiAccountStamp').value = existingAccount.concurrencyStamp;
            document.getElementById('MiAccountDisplayName').value = existingAccount.displayName || '';
            document.getElementById('ManualXiaomiUserId').value = existingAccount.xiaomiUserId || '';
            document.getElementById('ManualUserIdGroup').classList.add('d-none');
        } else {
            document.getElementById('BindMiAccountModalTitle').textContent = l('Accounts:BindModalTitle');
            document.getElementById('TargetMiAccountId').value = '';
            document.getElementById('TargetMiAccountStamp').value = '';
            document.getElementById('MiAccountDisplayName').value = '';
            document.getElementById('ManualUserIdGroup').classList.remove('d-none');
        }

        bsModal.show();
        startQrFlow();
    }

    modalEl.addEventListener('hidden.bs.modal', () => stopQrTimers());
    document.getElementById('TabBtnManualToken').addEventListener('shown.bs.tab', () => stopQrTimers());
    document.getElementById('TabBtnQrLogin').addEventListener('shown.bs.tab', () => startQrFlow());
    document.getElementById('BtnRefreshMiQr').addEventListener('click', () => startQrFlow());

    const openBtn = document.getElementById('BtnOpenBindMiAccount');
    if (openBtn) {
        openBtn.addEventListener('click', () => openBindModal(null));
    }

    document.getElementById('BtnRefreshMiAccounts').addEventListener('click', () => loadAccounts());

    let searchDebounce = null;
    document.getElementById('MiAccountSearchInput').addEventListener('input', () => {
        clearTimeout(searchDebounce);
        searchDebounce = setTimeout(() => loadAccounts(), 280);
    });

    document.getElementById('ManualMiTokenForm').addEventListener('submit', async e => {
        e.preventDefault();
        const targetId = document.getElementById('TargetMiAccountId').value;
        const targetStamp = document.getElementById('TargetMiAccountStamp').value;
        const displayName = document.getElementById('MiAccountDisplayName').value.trim() || null;
        const serviceToken = document.getElementById('ManualServiceToken').value.trim();
        const ssecurity = document.getElementById('ManualSsecurity').value.trim();
        const passToken = document.getElementById('ManualPassToken').value.trim() || null;

        const submitBtn = document.getElementById('BtnSubmitManualToken');
        submitBtn.disabled = true;
        try {
            if (targetId) {
                await abp.ajax({
                    url: `/api/mihome/accounts/${targetId}/token`,
                    type: 'PUT',
                    data: JSON.stringify({
                        serviceToken,
                        ssecurity,
                        passToken,
                        displayName,
                        concurrencyStamp: targetStamp
                    })
                });
                abp.notify.success(l('Accounts:NotifyUpdated'));
            } else {
                const xiaomiUserId = document.getElementById('ManualXiaomiUserId').value.trim();
                await abp.ajax({
                    url: '/api/mihome/accounts/token',
                    type: 'POST',
                    data: JSON.stringify({
                        xiaomiUserId,
                        serviceToken,
                        ssecurity,
                        passToken,
                        displayName
                    })
                });
                abp.notify.success(l('Accounts:NotifyBound'));
            }
            bsModal.hide();
            await loadAccounts();
        } finally {
            submitBtn.disabled = false;
        }
    });

    document.getElementById('MiAccountsTableBody').addEventListener('click', async e => {
        const reloginBtn = e.target.closest('.btn-relogin-mi');
        if (reloginBtn) {
            const acc = accountsCache.find(x => x.id === reloginBtn.dataset.id);
            if (acc) openBindModal(acc);
            return;
        }

        const delBtn = e.target.closest('.btn-delete-mi');
        if (delBtn) {
            const acc = accountsCache.find(x => x.id === delBtn.dataset.id);
            if (!acc) return;
            const confirmed = await abp.message.confirm(l('Accounts:ConfirmDelete', acc.displayName));
            if (!confirmed) return;

            await abp.ajax({
                url: `/api/mihome/accounts/${acc.id}`,
                type: 'DELETE'
            });
            abp.notify.success(l('Accounts:NotifyDeleted'));
            await loadAccounts();
        }
    });

    loadAccounts();
    }

    const appEl = document.getElementById('MiHomeAccountsApp');
    if (appEl) {
        init(appEl);
    }
})();
