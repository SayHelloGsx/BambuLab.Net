(function () {
    function init(root) {
        const l = abp.localization.getResource('BambuLabPrinter');

    const canUpdate = root.dataset.canUpdate === 'true';
    const canDelete = root.dataset.canDelete === 'true';

    const importModal = document.getElementById('ImportCloudModal') ? new bootstrap.Modal(document.getElementById('ImportCloudModal')) : null;
    const lanModal = document.getElementById('AddLanDeviceModal') ? new bootstrap.Modal(document.getElementById('AddLanDeviceModal')) : null;
    const editModal = document.getElementById('EditDeviceModal') ? new bootstrap.Modal(document.getElementById('EditDeviceModal')) : null;

    const modeNames = {
        0: l('Device:ModeCloudShort'),
        1: l('Device:ModeLanShort'),
        2: l('Device:ModeHybridShort')
    };

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    function formatRemainingMinutes(totalMinutes) {
        if (totalMinutes == null || totalMinutes < 0) return null;
        const hours = Math.floor(totalMinutes / 60);
        const mins = totalMinutes % 60;
        return hours > 0
            ? l('Device:RemainingHoursMinutes', hours, mins)
            : l('Device:RemainingMinutes', mins);
    }

    function pad2(n) {
        return String(n).padStart(2, '0');
    }

    function formatEstimatedFinish(remainingMinutes, lastReportAtUtc) {
        if (remainingMinutes == null || remainingMinutes <= 0) return null;
        const parsedBase = lastReportAtUtc ? Date.parse(lastReportAtUtc) : NaN;
        const baseMs = Number.isNaN(parsedBase) ? Date.now() : parsedBase;
        const finish = new Date(baseMs + remainingMinutes * 60000);
        const now = new Date();
        const timePart = `${pad2(finish.getHours())}:${pad2(finish.getMinutes())}`;
        let label;
        if (finish.getFullYear() !== now.getFullYear()) {
            label = `${finish.getFullYear()}-${pad2(finish.getMonth() + 1)}-${pad2(finish.getDate())} ${timePart}`;
        } else if (finish.getMonth() !== now.getMonth() || finish.getDate() !== now.getDate()) {
            label = `${pad2(finish.getMonth() + 1)}-${pad2(finish.getDate())} ${timePart}`;
        } else {
            label = timePart;
        }
        return { label, title: finish.toLocaleString() };
    }

    const AUTO_REFRESH_INTERVAL_MS = 30000;
    const AUTO_REFRESH_SECONDS = Math.round(AUTO_REFRESH_INTERVAL_MS / 1000);
    const AUTO_REFRESH_STORAGE_KEY = 'bbl.devices.autoRefresh';
    const toggleAutoRefresh = document.getElementById('ToggleAutoRefreshDevices');
    const labelAutoRefresh = document.getElementById('LabelAutoRefreshDevices');
    let autoRefreshTimer = null;
    let isLoadingDevices = false;

    if (labelAutoRefresh) {
        labelAutoRefresh.textContent = l('Device:SwitchAutoRefresh', AUTO_REFRESH_SECONDS);
    }

    function loadAutoRefreshPreference() {
        try {
            const saved = window.localStorage.getItem(AUTO_REFRESH_STORAGE_KEY);
            return saved === null ? true : saved === 'true';
        } catch {
            return true;
        }
    }

    function saveAutoRefreshPreference(enabled) {
        try {
            window.localStorage.setItem(AUTO_REFRESH_STORAGE_KEY, enabled ? 'true' : 'false');
        } catch {
            // Ignore storage errors (e.g. private browsing restrictions)
        }
    }

    let autoRefreshEnabled = loadAutoRefreshPreference();
    if (toggleAutoRefresh) {
        toggleAutoRefresh.checked = autoRefreshEnabled;
    }

    function stopAutoRefresh() {
        if (autoRefreshTimer !== null) {
            clearTimeout(autoRefreshTimer);
            autoRefreshTimer = null;
        }
    }

    function scheduleAutoRefresh() {
        stopAutoRefresh();
        if (!autoRefreshEnabled || document.hidden) return;
        autoRefreshTimer = setTimeout(() => {
            loadDevices({ silent: true });
        }, AUTO_REFRESH_INTERVAL_MS);
    }

    async function loadDevices(options) {
        const silent = !!(options && options.silent);
        if (isLoadingDevices) return;
        isLoadingDevices = true;
        stopAutoRefresh();

        const container = document.getElementById('DevicesFleetContainer');
        const filter = document.getElementById('DeviceSearchInput').value.trim();
        const mode = document.getElementById('FilterConnectionMode').value;

        const qs = new URLSearchParams();
        if (filter) qs.set('Filter', filter);
        if (mode !== '') qs.set('ConnectionMode', mode);

        try {
            const ajaxOptions = {
                url: '/api/bambulab-printer/devices' + (qs.toString() ? '?' + qs.toString() : ''),
                type: 'GET'
            };
            if (silent) {
                ajaxOptions.abpHandleError = false;
            }
            const res = await abp.ajax(ajaxOptions);

            if (!res.items || res.items.length === 0) {
                container.innerHTML = `<div class="bbl-empty-state" style="grid-column: 1 / -1;">
                    <strong>${escapeHtml(l('Device:EmptyTitle'))}</strong>
                    <p class="text-muted mb-0 mt-1">${escapeHtml(l('Device:EmptyDesc'))}</p>
                </div>`;
                return;
            }

            container.innerHTML = res.items.map(d => {
                const isMqttConnected = d.isMqttConnected || d.sessionState === 2;
                const isPrinterOnline = d.isPrinterOnline === true;
                const hasTelemetry = isPrinterOnline || !!d.lastReportAtUtc;
                const isPrinting = isPrinterOnline && (d.currentGcodeState === 'RUNNING' || d.currentGcodeState === 'PREPARE');
                const pct = d.currentProgressPercent ?? 0;
                const remainingText = isPrinting ? formatRemainingMinutes(d.remainingMinutes) : null;
                const eta = isPrinting ? formatEstimatedFinish(d.remainingMinutes, d.lastReportAtUtc) : null;

                let sessionBadge;
                if (isPrinterOnline) {
                    sessionBadge = `<span class="bbl-pill bbl-pill-online"><span class="bbl-dot"></span>${escapeHtml(l('Device:BadgeOnline'))}</span>`;
                } else if (isMqttConnected) {
                    const listenLabel = d.connectionMode === 1 ? l('Device:BadgeWaitingLan') : l('Device:BadgeOfflineCloudListening');
                    sessionBadge = `<span class="bbl-pill bbl-pill-warn" title="${escapeHtml(l('Device:BadgeOfflineTooltip'))}"><span class="bbl-dot"></span>${escapeHtml(listenLabel)}</span>`;
                } else {
                    sessionBadge = `<span class="bbl-pill">${escapeHtml(d.autoConnect ? l('Device:BadgeDisconnectedAuto') : l('Device:BadgeOnDemandIdle'))}</span>`;
                }

                const gcodeText = !isPrinterOnline && isMqttConnected
                    ? l('Device:StateOfflineOrOff')
                    : (d.currentGcodeState && d.currentGcodeState !== 'UNKNOWN' ? d.currentGcodeState : l('Device:StateIdleNotFetched'));
                const isDualExtruder = d.supportsDualExtruder === true || d.leftNozzleTemperature != null;
                const nozzleText = hasTelemetry && d.nozzleTemperature != null ? `${d.nozzleTemperature.toFixed(1)} °C` : '-- °C';
                const leftNozzleText = hasTelemetry && d.leftNozzleTemperature != null ? `${d.leftNozzleTemperature.toFixed(1)} °C` : '-- °C';
                const bedText = hasTelemetry && d.bedTemperature != null ? `${d.bedTemperature.toFixed(1)} °C` : '-- °C';
                const nozzleMetricsHtml = isDualExtruder
                    ? `<div>
                                <span class="bbl-metric-label">${escapeHtml(l('Device:MetricLeftNozzleTemp'))}</span>
                                <span class="bbl-metric-value bbl-tabular">${leftNozzleText}</span>
                            </div>
                            <div>
                                <span class="bbl-metric-label">${escapeHtml(l('Device:MetricRightNozzleTemp'))}</span>
                                <span class="bbl-metric-value bbl-tabular">${nozzleText}</span>
                            </div>`
                    : `<div>
                                <span class="bbl-metric-label">${escapeHtml(l('Device:MetricNozzleTemp'))}</span>
                                <span class="bbl-metric-value bbl-tabular">${nozzleText}</span>
                            </div>`;

                const adminBtns = [];
                if (canUpdate) {
                    adminBtns.push(`<button class="btn btn-sm btn-outline-secondary" data-action="edit" data-id="${d.id}">${escapeHtml(l('Device:BtnConfigure'))}</button>`);
                    const notifyLabel = d.enabledNotificationCount > 0
                        ? l('Notification:BtnConfigureCount', d.enabledNotificationCount)
                        : l('Notification:BtnConfigure');
                    adminBtns.push(`<button class="btn btn-sm btn-outline-secondary" data-action="notifications" data-id="${d.id}">${escapeHtml(notifyLabel)}</button>`);
                }
                if (canDelete) {
                    adminBtns.push(`<button class="btn btn-sm btn-outline-danger" data-action="delete" data-id="${d.id}" data-name="${escapeHtml(d.name)}">${escapeHtml(l('Common:Remove'))}</button>`);
                }

                return `<div class="bbl-device-card ${isPrinting ? 'bbl-device-card-active' : ''}">
                    <div>
                        <div class="d-flex justify-content-between align-items-start gap-2 mb-2">
                            <div>
                                <h5 class="mb-0 fw-semibold">${escapeHtml(d.name)}</h5>
                                <div class="small text-muted bbl-tabular">${escapeHtml(d.productName)} · ${escapeHtml(d.serial)}</div>
                            </div>
                            ${sessionBadge}
                        </div>
                        <div class="d-flex flex-wrap gap-1 mb-3">
                            <span class="bbl-pill">${escapeHtml(modeNames[d.connectionMode] ?? d.connectionMode)}</span>
                            ${d.ipAddress ? `<span class="bbl-pill bbl-tabular">${escapeHtml(d.ipAddress)}</span>` : ''}
                            ${d.autoConnect ? `<span class="bbl-pill">${escapeHtml(l('Device:PillPersistentDaemon'))}</span>` : ''}
                        </div>
                        <div class="bbl-metric-row ${isDualExtruder ? 'bbl-metric-row-dual' : ''} mb-3">
                            <div>
                                <span class="bbl-metric-label">${escapeHtml(l('Device:MetricJobState'))}</span>
                                <span class="bbl-metric-value bbl-tabular">${escapeHtml(gcodeText)}</span>
                            </div>
                            ${nozzleMetricsHtml}
                            <div>
                                <span class="bbl-metric-label">${escapeHtml(l('Device:MetricBedTemp'))}</span>
                                <span class="bbl-metric-value bbl-tabular">${bedText}</span>
                            </div>
                        </div>
                        <div>
                            <div class="d-flex justify-content-between small text-muted mb-1">
                                <span>${escapeHtml(l('Device:MetricPrintProgress'))}</span>
                                <span class="bbl-tabular">${remainingText ? `${escapeHtml(l('Device:MetricRemainingTime'))} ${escapeHtml(remainingText)} · ` : ''}${pct}%</span>
                            </div>
                            <div class="bbl-progress-track">
                                <div class="bbl-progress-fill" style="width: ${Math.min(100, Math.max(0, pct))}%;"></div>
                            </div>
                            ${eta ? `<div class="d-flex justify-content-between align-items-center small text-muted mt-1">
                                <span>${escapeHtml(l('Device:MetricEstimatedFinish'))}</span>
                                <span class="bbl-tabular" title="${escapeHtml(eta.title)}">${escapeHtml(eta.label)}</span>
                            </div>` : ''}
                        </div>
                    </div>
                    <div class="d-flex justify-content-between align-items-center pt-2 border-top">
                        <div class="d-flex gap-1">${adminBtns.join('')}</div>
                        <a class="btn btn-sm bbl-btn-primary" href="/BambuLabPrinter/Devices/Console/${d.id}">${escapeHtml(l('Device:BtnOpenConsole'))}</a>
                    </div>
                </div>`;
            }).join('');
        } catch (err) {
            if (!silent) {
                container.innerHTML = `<div class="text-danger">${escapeHtml(l('Device:LoadFleetFailed'))}</div>`;
            }
        } finally {
            isLoadingDevices = false;
            scheduleAutoRefresh();
        }
    }

    const btnImport = document.getElementById('BtnOpenImportCloud');
    if (btnImport) {
        btnImport.addEventListener('click', async () => {
            const select = document.getElementById('SelectImportAccount');
            const accountsRes = await abp.ajax({ url: '/api/bambulab-printer/accounts', type: 'GET' });
            if (!accountsRes.items || accountsRes.items.length === 0) {
                abp.notify.warn(l('Device:WarnBindAccountFirst'));
                return;
            }
            select.innerHTML = accountsRes.items.map(a => `<option value="${a.id}">${escapeHtml(a.account)} (${escapeHtml(a.userName)})</option>`).join('');
            document.getElementById('CloudCandidatesBody').innerHTML = `<tr><td colspan="5" class="text-muted">${escapeHtml(l('Device:ImportClickFetchHint'))}</td></tr>`;
            importModal.show();
        });
    }

    document.getElementById('BtnFetchCloudDevices')?.addEventListener('click', async () => {
        const accountId = document.getElementById('SelectImportAccount').value;
        if (!accountId) return;
        const tbody = document.getElementById('CloudCandidatesBody');
        tbody.innerHTML = `<tr><td colspan="5" class="text-muted">${escapeHtml(l('Device:ImportQuerying'))}</td></tr>`;
        const list = await abp.ajax({ url: `/api/bambulab-printer/devices/cloud/${accountId}`, type: 'GET' });
        if (!list || list.length === 0) {
            tbody.innerHTML = `<tr><td colspan="5" class="text-muted">${escapeHtml(l('Device:ImportNoDevices'))}</td></tr>`;
            return;
        }
        tbody.innerHTML = list.map(c => `<tr>
            <td><input type="checkbox" class="form-check-input cloud-pick" data-serial="${escapeHtml(c.serial)}" ${c.alreadyImported ? 'disabled' : 'checked'} /></td>
            <td>
                <div class="fw-semibold">
                    ${escapeHtml(c.name)}
                    <span class="bbl-pill ${c.online ? 'bbl-pill-online' : ''} ms-1">${escapeHtml(c.online ? l('Device:BadgeCloudOnline') : l('Device:BadgeCloudOffline'))}</span>
                    ${c.alreadyImported ? `<span class="badge bg-secondary ms-1">${escapeHtml(l('Device:BadgeAlreadyImported'))}</span>` : ''}
                </div>
                <div class="small text-muted bbl-tabular">${escapeHtml(c.serial)}</div>
            </td>
            <td>${escapeHtml(c.productName || c.modelName)}</td>
            <td><input type="text" class="form-control form-control-sm bbl-tabular cloud-ip" placeholder="${escapeHtml(l('Device:PlaceholderOptionalIp'))}" ${c.alreadyImported ? 'disabled' : ''} /></td>
            <td><input type="checkbox" class="form-check-input cloud-auto" ${c.alreadyImported ? 'disabled' : 'checked'} /></td>
        </tr>`).join('');
    });

    document.getElementById('ImportCloudForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        const accountId = document.getElementById('SelectImportAccount').value;
        const rows = Array.from(document.querySelectorAll('#CloudCandidatesBody tr'));
        const items = [];
        rows.forEach(tr => {
            const cb = tr.querySelector('.cloud-pick');
            if (cb && cb.checked && !cb.disabled) {
                items.push({
                    serial: cb.dataset.serial,
                    lanIpAddress: tr.querySelector('.cloud-ip')?.value.trim() || null,
                    autoConnect: tr.querySelector('.cloud-auto')?.checked ?? false
                });
            }
        });
        if (items.length === 0) {
            abp.notify.warn(l('Device:WarnPickAtLeastOne'));
            return;
        }
        await abp.ajax({
            url: '/api/bambulab-printer/devices/import-cloud',
            type: 'POST',
            data: JSON.stringify({ accountId, items })
        });
        importModal.hide();
        abp.notify.success(l('Device:NotifyImportedCount', items.length));
        await loadDevices();
    });

    document.getElementById('BtnOpenAddLanDevice')?.addEventListener('click', () => {
        document.getElementById('AddLanDeviceForm').reset();
        lanModal.show();
    });

    document.getElementById('AddLanDeviceForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        const prod = document.getElementById('LanProductName').value;
        await abp.ajax({
            url: '/api/bambulab-printer/devices/lan',
            type: 'POST',
            data: JSON.stringify({
                serial: document.getElementById('LanSerial').value.trim(),
                name: document.getElementById('LanName').value.trim(),
                modelName: prod,
                productName: prod,
                ipAddress: document.getElementById('LanIpAddress').value.trim(),
                accessCode: document.getElementById('LanAccessCode').value.trim(),
                autoConnect: document.getElementById('LanAutoConnect').checked
            })
        });
        lanModal.hide();
        abp.notify.success(l('Device:NotifyLanAdded'));
        await loadDevices();
    });

    document.getElementById('DevicesFleetContainer').addEventListener('click', async function (e) {
        const btn = e.target.closest('button[data-action]');
        if (!btn) return;
        const id = btn.dataset.id;

        if (btn.dataset.action === 'notifications') {
            if (window.bambuNotificationModal) {
                await window.bambuNotificationModal.open(id, () => loadDevices());
            }
        } else if (btn.dataset.action === 'edit') {
            const d = await abp.ajax({ url: `/api/bambulab-printer/devices/${id}`, type: 'GET' });
            document.getElementById('EditDeviceId').value = d.id;
            document.getElementById('EditDeviceStamp').value = d.concurrencyStamp;
            document.getElementById('EditDeviceName').value = d.name;
            document.getElementById('EditConnectionMode').value = String(d.connectionMode);
            document.getElementById('EditIpAddress').value = d.ipAddress || '';
            document.getElementById('EditAccessCode').value = '';
            document.getElementById('EditIsEnabled').checked = d.isEnabled;
            document.getElementById('EditAutoConnect').checked = d.autoConnect;
            editModal.show();
        } else if (btn.dataset.action === 'delete') {
            const ok = await abp.message.confirm(l('Device:ConfirmRemove', btn.dataset.name));
            if (ok) {
                await abp.ajax({ url: `/api/bambulab-printer/devices/${id}`, type: 'DELETE' });
                abp.notify.success(l('Device:NotifyRemoved'));
                await loadDevices();
            }
        }
    });

    document.getElementById('EditDeviceForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        const id = document.getElementById('EditDeviceId').value;
        let stamp = document.getElementById('EditDeviceStamp').value;

        const updated = await abp.ajax({
            url: `/api/bambulab-printer/devices/${id}`,
            type: 'PUT',
            data: JSON.stringify({
                name: document.getElementById('EditDeviceName').value.trim(),
                isEnabled: document.getElementById('EditIsEnabled').checked,
                autoConnect: document.getElementById('EditAutoConnect').checked,
                concurrencyStamp: stamp
            })
        });

        stamp = updated.concurrencyStamp;
        await abp.ajax({
            url: `/api/bambulab-printer/devices/${id}/connection`,
            type: 'PUT',
            data: JSON.stringify({
                connectionMode: parseInt(document.getElementById('EditConnectionMode').value, 10),
                ipAddress: document.getElementById('EditIpAddress').value.trim() || null,
                accessCode: document.getElementById('EditAccessCode').value.trim() || null,
                concurrencyStamp: stamp
            })
        });

        editModal.hide();
        abp.notify.success(l('Device:NotifyConfigSaved'));
        await loadDevices();
    });

    document.getElementById('BtnRefreshDevices').addEventListener('click', () => loadDevices());
    document.getElementById('FilterConnectionMode').addEventListener('change', () => loadDevices());
    document.getElementById('DeviceSearchInput').addEventListener('keydown', e => {
        if (e.key === 'Enter') loadDevices();
    });

    toggleAutoRefresh?.addEventListener('change', () => {
        autoRefreshEnabled = toggleAutoRefresh.checked;
        saveAutoRefreshPreference(autoRefreshEnabled);
        if (autoRefreshEnabled) {
            scheduleAutoRefresh();
        } else {
            stopAutoRefresh();
        }
    });

    document.addEventListener('visibilitychange', () => {
        if (document.hidden) {
            stopAutoRefresh();
        } else if (autoRefreshEnabled) {
            loadDevices({ silent: true });
        }
    });

    window.addEventListener('pagehide', stopAutoRefresh);

    loadDevices();
    }

    const root = document.getElementById('BambuDevicesApp');
    if (root) {
        init(root);
    }
})();
