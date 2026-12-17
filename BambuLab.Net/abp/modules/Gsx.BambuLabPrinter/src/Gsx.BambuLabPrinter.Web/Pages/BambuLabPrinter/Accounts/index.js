(function () {
    function init(root) {
        const l = abp.localization.getResource('BambuLabPrinter');

        const canUpdate = root.dataset.canUpdate === 'true';
        const canDelete = root.dataset.canDelete === 'true';
        const canManageAll = root.dataset.canManageAll === 'true';
        const colCount = canManageAll ? 8 : 7;

    const modalEl = document.getElementById('BindAccountModal');
    const bindModal = modalEl ? new bootstrap.Modal(modalEl) : null;

    const methodLabels = {
        0: l('Account:MethodPasswordShort'),
        1: l('Account:MethodCodeShort'),
        2: l('Account:MethodTokenShort')
    };
    const cloudLabels = {
        0: l('Account:RegionGlobalShort'),
        1: l('Account:RegionChinaShort')
    };

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    function getSelectedMethod() {
        const checked = document.querySelector('input[name="LoginMethodRadio"]:checked');
        return checked ? parseInt(checked.value, 10) : 0;
    }

    function syncMethodPanes() {
        const method = getSelectedMethod();
        document.getElementById('PaneMethodPassword').classList.toggle('d-none', method !== 0);
        document.getElementById('PaneMethodEmailCode').classList.toggle('d-none', method !== 1);
        document.getElementById('PaneMethodToken').classList.toggle('d-none', method !== 2);
    }

    function resetChallengeBoxes() {
        document.getElementById('ChallengeTfaKey').value = '';
        document.getElementById('InputChallengeEmailCode').value = '';
        document.getElementById('InputChallengeTfaCode').value = '';
        document.getElementById('ChallengeVerifyCodeBox').classList.add('d-none');
        document.getElementById('ChallengeTfaBox').classList.add('d-none');
    }

    async function loadAccounts() {
        const tbody = document.getElementById('AccountsTableBody');
        const filter = document.getElementById('AccountSearchInput').value.trim();

        try {
            const res = await abp.ajax({
                url: '/api/bambulab-printer/accounts' + (filter ? '?Filter=' + encodeURIComponent(filter) : ''),
                type: 'GET'
            });

            if (!res.items || res.items.length === 0) {
                tbody.innerHTML = `<tr><td colspan="${colCount}"><div class="bbl-empty-state"><strong>${escapeHtml(l('Account:EmptyTitle'))}</strong><p class="text-muted mb-0 mt-1">${escapeHtml(l('Account:EmptyDesc'))}</p></div></td></tr>`;
                return;
            }

            tbody.innerHTML = res.items.map(item => {
                const statusPill = item.hasValidSession
                    ? `<span class="bbl-pill bbl-pill-online"><span class="bbl-dot"></span>${escapeHtml(l('Account:StatusValid'))}</span>`
                    : `<span class="bbl-pill bbl-pill-warn"><span class="bbl-dot"></span>${escapeHtml(l('Account:StatusRenewNeeded'))}</span>`;
                const expText = item.tokenExpiresAtUtc ? new Date(item.tokenExpiresAtUtc).toLocaleString() : '-';
                const ownerCol = canManageAll ? `<td class="bbl-tabular small text-muted">${escapeHtml(item.ownerId)}</td>` : '';

                const actions = [];
                if (canUpdate) {
                    actions.push(`<button class="btn btn-sm btn-outline-secondary me-1" data-action="sync" data-id="${item.id}" data-stamp="${escapeHtml(item.concurrencyStamp)}">${escapeHtml(l('Account:BtnSyncSession'))}</button>`);
                    actions.push(`<button class="btn btn-sm btn-outline-secondary me-1" data-action="edit" data-id="${item.id}">${escapeHtml(l('Account:BtnEditCredentials'))}</button>`);
                }
                if (canDelete) {
                    actions.push(`<button class="btn btn-sm btn-outline-danger" data-action="delete" data-id="${item.id}" data-name="${escapeHtml(item.account)}">${escapeHtml(l('Common:Delete'))}</button>`);
                }

                return `<tr>
                    <td class="fw-semibold">${escapeHtml(item.account)}</td>
                    <td>${escapeHtml(cloudLabels[item.cloudType] ?? item.cloudType)}</td>
                    <td>${escapeHtml(methodLabels[item.loginMethod] ?? item.loginMethod)}</td>
                    <td class="bbl-tabular">${escapeHtml(item.userName)}</td>
                    <td>${statusPill}</td>
                    <td class="bbl-tabular small text-muted">${escapeHtml(expText)}</td>
                    ${ownerCol}
                    <td class="text-end">${actions.join('')}</td>
                </tr>`;
            }).join('');
        } catch (err) {
            tbody.innerHTML = `<tr><td colspan="${colCount}" class="text-danger">${escapeHtml(l('Common:LoadFailedRetry'))}</td></tr>`;
        }
    }

    document.querySelectorAll('input[name="LoginMethodRadio"]').forEach(el => {
        el.addEventListener('change', () => {
            resetChallengeBoxes();
            syncMethodPanes();
        });
    });

    const btnOpen = document.getElementById('BtnOpenBindAccount');
    if (btnOpen) {
        btnOpen.addEventListener('click', () => {
            document.getElementById('BindAccountForm').reset();
            document.getElementById('EditAccountId').value = '';
            document.getElementById('EditAccountConcurrencyStamp').value = '';
            document.getElementById('InputAccountName').disabled = false;
            document.getElementById('SelectCloudType').disabled = false;
            document.getElementById('BindAccountModalTitle').textContent = l('Account:BindButton');
            document.getElementById('MethodPassword').checked = true;
            resetChallengeBoxes();
            syncMethodPanes();
            bindModal.show();
        });
    }

    document.getElementById('BtnSendEmailCode').addEventListener('click', async function () {
        const email = document.getElementById('InputAccountName').value.trim();
        const cloudType = parseInt(document.getElementById('SelectCloudType').value, 10);
        if (!email) {
            abp.notify.warn(l('Account:WarnEnterPhoneOrEmail'));
            return;
        }
        this.disabled = true;
        try {
            await abp.ajax({
                url: '/api/bambulab-printer/accounts/send-email-code',
                type: 'POST',
                data: JSON.stringify({ email, cloudType })
            });
            abp.notify.success(email.includes('@') ? l('Account:NotifyEmailCodeSent') : l('Account:NotifySmsCodeSent'));
        } finally {
            setTimeout(() => { this.disabled = false; }, 5000);
        }
    });

    document.getElementById('BindAccountForm').addEventListener('submit', async function (e) {
        e.preventDefault();
        const editId = document.getElementById('EditAccountId').value;
        const stamp = document.getElementById('EditAccountConcurrencyStamp').value;
        const method = getSelectedMethod();

        const payload = {
            account: document.getElementById('InputAccountName').value.trim(),
            cloudType: parseInt(document.getElementById('SelectCloudType').value, 10),
            loginMethod: method,
            password: method === 0 ? document.getElementById('InputPassword').value : null,
            verificationCode: method === 1
                ? document.getElementById('InputDirectEmailCode').value.trim()
                : document.getElementById('InputChallengeEmailCode').value.trim(),
            tfaKey: document.getElementById('ChallengeTfaKey').value || null,
            tfaCode: document.getElementById('InputChallengeTfaCode').value.trim() || null,
            accessToken: method === 2 ? document.getElementById('InputAccessToken').value.trim() : null,
            refreshToken: method === 2 ? document.getElementById('InputRefreshToken').value.trim() : null
        };

        if (editId) {
            payload.concurrencyStamp = stamp;
        }

        const btn = document.getElementById('BtnSubmitAccount');
        btn.disabled = true;
        try {
            const res = await abp.ajax({
                url: editId ? `/api/bambulab-printer/accounts/${editId}/credentials` : '/api/bambulab-printer/accounts',
                type: editId ? 'PUT' : 'POST',
                data: JSON.stringify(payload)
            });

            if (res.status === 1) {
                document.getElementById('ChallengeVerifyCodeBox').classList.remove('d-none');
                abp.notify.info(l('Account:NotifyChallengeCodePrompt'));
                return;
            }
            if (res.status === 2) {
                document.getElementById('ChallengeTfaKey').value = res.tfaKey || '';
                document.getElementById('ChallengeTfaBox').classList.remove('d-none');
                abp.notify.info(l('Account:NotifyTfaPrompt'));
                return;
            }

            bindModal.hide();
            abp.notify.success(editId ? l('Account:NotifyUpdated') : l('Account:NotifyBound'));
            await loadAccounts();
        } finally {
            btn.disabled = false;
        }
    });

    document.getElementById('AccountsTableBody').addEventListener('click', async function (e) {
        const btn = e.target.closest('button[data-action]');
        if (!btn) return;
        const action = btn.dataset.action;
        const id = btn.dataset.id;

        if (action === 'sync') {
            await abp.ajax({
                url: `/api/bambulab-printer/accounts/${id}/sync`,
                type: 'PUT',
                data: JSON.stringify({ concurrencyStamp: btn.dataset.stamp })
            });
            abp.notify.success(l('Account:NotifySynced'));
            await loadAccounts();
        } else if (action === 'edit') {
            const acc = await abp.ajax({ url: `/api/bambulab-printer/accounts/${id}`, type: 'GET' });
            document.getElementById('BindAccountForm').reset();
            document.getElementById('EditAccountId').value = acc.id;
            document.getElementById('EditAccountConcurrencyStamp').value = acc.concurrencyStamp;
            document.getElementById('InputAccountName').value = acc.account;
            document.getElementById('InputAccountName').disabled = true;
            document.getElementById('SelectCloudType').value = String(acc.cloudType);
            document.getElementById('SelectCloudType').disabled = true;
            document.getElementById('BindAccountModalTitle').textContent = l('Account:EditModalTitle', acc.account);
            document.querySelector(`input[name="LoginMethodRadio"][value="${acc.loginMethod}"]`).checked = true;
            resetChallengeBoxes();
            syncMethodPanes();
            bindModal.show();
        } else if (action === 'delete') {
            const confirmed = await abp.message.confirm(l('Account:ConfirmDelete', btn.dataset.name));
            if (confirmed) {
                await abp.ajax({ url: `/api/bambulab-printer/accounts/${id}`, type: 'DELETE' });
                abp.notify.success(l('Account:NotifyDeleted'));
                await loadAccounts();
            }
        }
    });

    document.getElementById('BtnRefreshAccounts').addEventListener('click', loadAccounts);
    document.getElementById('AccountSearchInput').addEventListener('keydown', e => {
        if (e.key === 'Enter') loadAccounts();
    });

    loadAccounts();
    }

    const root = document.getElementById('BambuAccountsApp');
    if (root) {
        init(root);
    }
})();
