(function () {
    function init(root) {
        const l = abp.localization.getResource('BambuLabPrinter');

    const deviceId = root.dataset.deviceId;
    const canControl = root.dataset.canControl === 'true';
    const canFiles = root.dataset.canFiles === 'true';

    const startModalEl = document.getElementById('StartPrintModal');
    const startModal = startModalEl ? new bootstrap.Modal(startModalEl) : null;
    const skipModalEl = document.getElementById('SkipObjectsModal');
    const skipModal = skipModalEl ? new bootstrap.Modal(skipModalEl) : null;

    let currentLightOn = false;
    let cameraTimer = null;

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    function normalizeHexColor(rgba) {
        if (!rgba || rgba.length < 6) return '#dce3df';
        return '#' + rgba.substring(0, 6);
    }

    function formatBytes(bytes) {
        if (!bytes || bytes <= 0) return '0 B';
        const units = ['B', 'KB', 'MB', 'GB'];
        const i = Math.min(units.length - 1, Math.floor(Math.log(bytes) / Math.log(1024)));
        return (bytes / Math.pow(1024, i)).toFixed(i === 0 ? 0 : 1) + ' ' + units[i];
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

    function formatNozzleSpec(diameter, nozzleType) {
        if (diameter == null || diameter <= 0 || !nozzleType || nozzleType === 'Unknown') {
            return '';
        }
        return `${Number(diameter).toFixed(1)}mm`;
    }

    function resolveTempTargetLabel(target) {
        switch (target) {
            case 'LeftNozzle': return l('Console:LabelLeftNozzleTemp');
            case 'RightNozzle': return l('Console:LabelRightNozzleTemp');
            case 'Nozzle': return l('Console:LabelNozzleTemp');
            case 'Chamber': return l('Console:LabelChamberTemp');
            default: return l('Console:LabelBedTemp');
        }
    }

    function renderTraySlot(tray, activeTrayId, unitLabel) {
        const color = normalizeHexColor(tray.colorHex);
        const isActive = activeTrayId === tray.id;
        const remain = tray.remainPercent != null ? `${tray.remainPercent}%` : '';
        return `<div class="bbl-spool-slot ${isActive ? 'active-tray' : ''}" title="${escapeHtml(unitLabel)}">
            <div class="bbl-spool-swatch" style="background-color: ${escapeHtml(color)};"></div>
            <div class="small fw-semibold text-truncate">${escapeHtml(tray.isEmpty ? l('Console:EmptySlot') : (tray.trayType || tray.displayName))}</div>
            <div class="d-flex justify-content-between small text-muted bbl-tabular">
                <span>#${tray.id}</span>
                <span>${escapeHtml(remain)}</span>
            </div>
        </div>`;
    }

    function renderTelemetry(t) {
        const badge = document.getElementById('ConsoleSessionBadge');
        const offlineBanner = document.getElementById('PrinterOfflineBanner');
        const hasTelemetry = t.isPrinterOnline || !!t.lastReportAtUtc;

        if (t.isPrinterOnline) {
            badge.className = 'bbl-pill bbl-pill-online';
            badge.innerHTML = `<span class="bbl-dot"></span>${escapeHtml(l('Device:BadgeOnline'))}`;
            offlineBanner?.classList.add('d-none');
        } else if (t.isMqttConnected) {
            badge.className = 'bbl-pill bbl-pill-warn';
            const listenLabel = t.connectionMode === 1 ? l('Device:BadgeWaitingLan') : l('Device:BadgeOfflineCloudListening');
            badge.innerHTML = `<span class="bbl-dot"></span>${escapeHtml(listenLabel)}`;
            if (offlineBanner) {
                const lastSeen = t.lastReportAtUtc
                    ? l('Console:OfflineBannerLastSeen', new Date(t.lastReportAtUtc).toLocaleString())
                    : '';
                offlineBanner.classList.remove('d-none');
                offlineBanner.innerHTML = `<strong>${escapeHtml(l('Console:OfflineBannerTitle', lastSeen))}</strong>${escapeHtml(l('Console:OfflineBannerBody'))}`;
            }
        } else {
            badge.className = 'bbl-pill';
            badge.textContent = l('Console:BadgeDisconnected');
            offlineBanner?.classList.add('d-none');
        }

        const fwText = t.firmwareVersion || '--';
        const wifiText = t.wifiSignalDbm != null ? `${t.wifiSignalDbm} dBm` : '--';
        document.getElementById('ConsoleMetaLine').textContent = l('Console:MetaLineFormat', t.detectedModel, fwText, wifiText);

        const controlBlockedBySig = !!(t.mqttSignatureRequired || t.writeControlRejected);
        document.getElementById('AuthControlBanner').classList.toggle('d-none', !controlBlockedBySig);

        const restrictedSelector = '#BtnPausePrint, #BtnResumePrint, #BtnStopPrint, #BtnOpenSkipModal, #SpeedLevelGroup button, button[data-temp-target], #BtnHomeAll, #BtnHomeCenter, button[data-axis], #GcodeSendForm button[type="submit"], #BtnUnloadFilament, #BtnResumeFilament, button[data-ftp-action="print"]';
        document.querySelectorAll(restrictedSelector).forEach(el => {
            el.disabled = controlBlockedBySig;
        });

        const hmsBanner = document.getElementById('HmsAlertBanner');
        if (t.hmsAlerts && t.hmsAlerts.length > 0) {
            hmsBanner.classList.remove('d-none');
            hmsBanner.innerHTML = `<strong>${escapeHtml(l('Console:HmsBannerTitle'))}</strong> ` + t.hmsAlerts.map(a => `<code class="me-2">${escapeHtml(a.code)}</code>`).join('');
        } else {
            hmsBanner.classList.add('d-none');
        }

        currentLightOn = (t.chamberLight || '').toLowerCase() === 'on';
        const lblLight = document.getElementById('LabelLightState');
        if (lblLight) lblLight.textContent = hasTelemetry ? (currentLightOn ? l('Console:LightOn') : l('Console:LightOff')) : '--';

        document.getElementById('BadgeStage').textContent = t.isPrinterOnline
            ? (t.currentStage && t.currentStage !== 'UNKNOWN' ? t.currentStage : 'IDLE')
            : (t.isMqttConnected ? 'OFFLINE' : 'DISCONNECTED');
        document.getElementById('JobFileName').textContent = t.subtaskName || t.fileName || l('Console:NoActivePrintJob');
        document.getElementById('JobLayers').textContent = `${t.currentLayer} / ${t.totalLayers}`;
        document.getElementById('JobRemaining').textContent = t.remainingMinutes != null ? l('Console:MinutesUnit', t.remainingMinutes) : '--';
        const etaEl = document.getElementById('JobEstimatedFinish');
        if (etaEl) {
            const isPrinting = t.isPrinterOnline && (t.gcodeState === 'RUNNING' || t.gcodeState === 'PREPARE');
            const eta = isPrinting ? formatEstimatedFinish(t.remainingMinutes, t.lastReportAtUtc) : null;
            etaEl.textContent = eta ? eta.label : '--';
            if (eta) {
                etaEl.setAttribute('title', eta.title);
            } else {
                etaEl.removeAttribute('title');
            }
        }
        document.getElementById('JobGcodeStateLabel').textContent = t.isPrinterOnline
            ? (t.gcodeState || 'IDLE')
            : (t.isMqttConnected ? l('Console:StateOfflineNoHeartbeat') : l('Console:BadgeDisconnected'));
        const pct = t.progressPercent ?? 0;
        document.getElementById('JobPercentLabel').textContent = `${pct}%`;
        document.getElementById('JobProgressBar').style.width = `${Math.min(100, Math.max(0, pct))}%`;

        document.querySelectorAll('#SpeedLevelGroup button[data-speed]').forEach(btn => {
            btn.classList.toggle('active', parseInt(btn.dataset.speed, 10) === t.speedLevel);
        });

        const isDualExtruder = t.supportsDualExtruder === true || t.leftNozzleTemp != null || root.dataset.dualExtruder === 'true';
        if (isDualExtruder) {
            root.dataset.dualExtruder = 'true';
        }

        const leftNozzleRow = document.getElementById('LeftNozzleRow');
        if (leftNozzleRow) {
            leftNozzleRow.classList.toggle('d-none', !isDualExtruder);
        }
        const lblPrimaryNozzle = document.getElementById('LabelPrimaryNozzleTemp');
        if (lblPrimaryNozzle) {
            lblPrimaryNozzle.textContent = isDualExtruder ? l('Console:LabelRightNozzleTemp') : l('Console:LabelNozzleTemp');
        }
        const btnSetPrimaryNozzle = document.getElementById('BtnSetPrimaryNozzleTemp');
        if (btnSetPrimaryNozzle) {
            btnSetPrimaryNozzle.dataset.tempTarget = isDualExtruder ? 'RightNozzle' : 'Nozzle';
        }

        const valLeftCur = document.getElementById('ValLeftNozzleCur');
        const valLeftTar = document.getElementById('ValLeftNozzleTar');
        if (valLeftCur) {
            valLeftCur.textContent = hasTelemetry && t.leftNozzleTemp != null ? t.leftNozzleTemp.toFixed(1) : '--';
        }
        if (valLeftTar) {
            valLeftTar.textContent = t.leftNozzleTargetTemp != null ? t.leftNozzleTargetTemp.toFixed(0) : '0';
        }

        document.getElementById('BadgeLeftNozzleActive')?.classList.toggle('d-none', !(hasTelemetry && isDualExtruder && t.activeExtruderIndex === 1));
        document.getElementById('BadgeRightNozzleActive')?.classList.toggle('d-none', !(hasTelemetry && isDualExtruder && t.activeExtruderIndex === 0));

        const leftSpecEl = document.getElementById('MetaLeftNozzleSpec');
        if (leftSpecEl) {
            const leftSpec = formatNozzleSpec(t.leftNozzleDiameter, t.leftNozzleType);
            leftSpecEl.textContent = leftSpec;
            leftSpecEl.classList.toggle('d-none', !(hasTelemetry && leftSpec));
        }
        const rightSpecEl = document.getElementById('MetaRightNozzleSpec');
        if (rightSpecEl) {
            const rightSpec = formatNozzleSpec(t.nozzleDiameter, t.nozzleType);
            rightSpecEl.textContent = rightSpec;
            rightSpecEl.classList.toggle('d-none', !(hasTelemetry && rightSpec));
        }

        document.getElementById('ValNozzleCur').textContent = hasTelemetry ? t.nozzleTemp.toFixed(1) : '--';
        document.getElementById('ValNozzleTar').textContent = t.nozzleTargetTemp != null ? t.nozzleTargetTemp.toFixed(0) : '0';
        document.getElementById('ValBedCur').textContent = hasTelemetry ? t.bedTemp.toFixed(1) : '--';
        document.getElementById('ValBedTar').textContent = t.bedTargetTemp != null ? t.bedTargetTemp.toFixed(0) : '0';
        document.getElementById('ValChamberCur').textContent = t.chamberTemp != null ? t.chamberTemp.toFixed(1) : '--';

        document.getElementById('FanPart').textContent = `${t.partCoolingFanPercent}%`;
        document.getElementById('FanAux').textContent = `${t.auxiliaryFanPercent}%`;
        document.getElementById('FanChamber').textContent = `${t.chamberFanPercent}%`;
        document.getElementById('FanHeatbreak').textContent = `${t.heatbreakFanPercent}%`;
        document.getElementById('DoorAndSdStatus').textContent = l(
            'Console:DoorAndSdFormat',
            hasTelemetry ? (t.isDoorOpen ? l('Console:DoorOpen') : l('Console:DoorClosed')) : '--',
            hasTelemetry ? (t.hasSdCard ? l('Console:SdReady') : l('Console:SdMissing')) : '--'
        );

        const rtspsBar = document.getElementById('RtspsInfoBar');
        if (t.camera && t.camera.streamType === 'Rtsps' && t.camera.rtspsUrl) {
            rtspsBar.classList.remove('d-none');
            rtspsBar.textContent = l('Console:RtspsStreamUrl', t.camera.rtspsUrl);
        } else {
            rtspsBar.classList.add('d-none');
        }

        const amsContainer = document.getElementById('AmsUnitsContainer');
        const sections = [];
        if (t.amsUnits && t.amsUnits.length > 0) {
            t.amsUnits.forEach(unit => {
                const hum = unit.humidityRawPercent != null
                    ? `${unit.humidityRawPercent}% RH`
                    : l('Console:HumidityLevel', unit.humidityLevel || '-');
                sections.push(`<div>
                    <div class="d-flex justify-content-between small text-muted mb-1">
                        <span class="fw-semibold text-dark">AMS #${unit.id + 1}</span>
                        <span class="bbl-tabular">${unit.temperature.toFixed(1)} °C · ${escapeHtml(l('Console:HumidityLabel', hum))}</span>
                    </div>
                    <div class="bbl-spool-grid">
                        ${unit.trays.map(tr => renderTraySlot(tr, t.activeTrayId, `AMS #${unit.id + 1}`)).join('')}
                    </div>
                </div>`);
            });
        }
        if (t.externalSpool) {
            const extLabel = l('Console:ExternalSpoolTitle');
            sections.push(`<div>
                <div class="small fw-semibold mb-1">${escapeHtml(extLabel)}</div>
                <div class="bbl-spool-grid">
                    ${renderTraySlot(t.externalSpool, t.activeTrayId, extLabel)}
                </div>
            </div>`);
        }
        if (sections.length > 0) {
            amsContainer.innerHTML = sections.join('');
        }
    }

    async function pollTelemetry(connectIfIdle = false) {
        try {
            const t = await abp.ajax({
                url: `/api/bambulab-printer/runtime/${deviceId}/telemetry?connectIfIdle=${connectIfIdle}`,
                type: 'GET'
            });
            renderTelemetry(t);
        } catch (err) {
            // Avoid toast spam during background poll
        }
    }

    function refreshCameraSnapshot() {
        const img = document.getElementById('CameraSnapshotImg');
        const placeholder = document.getElementById('CameraPlaceholderText');
        img.onload = () => {
            placeholder.classList.add('d-none');
            img.classList.remove('d-none');
        };
        img.onerror = () => {
            abp.notify.warn(l('Console:WarnCameraSnapshotFailed'));
        };
        img.src = `/api/bambulab-printer/runtime/${deviceId}/camera/snapshot?ts=${Date.now()}`;
    }

    async function loadFtpFiles() {
        if (!canFiles) return;
        const dir = document.getElementById('SelectFtpDir').value;
        const tbody = document.getElementById('FtpFilesBody');
        tbody.innerHTML = `<tr><td colspan="4" class="text-muted small py-2">${escapeHtml(l('Console:FtpConnecting'))}</td></tr>`;
        try {
            const list = await abp.ajax({
                url: `/api/bambulab-printer/runtime/${deviceId}/files?directory=${encodeURIComponent(dir)}`,
                type: 'GET'
            });
            if (!list || list.length === 0) {
                tbody.innerHTML = `<tr><td colspan="4" class="text-muted small py-2">${escapeHtml(l('Console:FtpEmptyDir'))}</td></tr>`;
                return;
            }
            tbody.innerHTML = list.map(f => {
                const canPrint = !f.isDirectory && (f.name.toLowerCase().endsWith('.3mf') || f.name.toLowerCase().endsWith('.gcode'));
                return `<tr>
                    <td class="bbl-tabular small">${f.isDirectory ? '📁 ' : ''}${escapeHtml(f.name)}</td>
                    <td class="bbl-tabular small text-muted">${f.isDirectory ? '-' : formatBytes(f.sizeBytes)}</td>
                    <td class="bbl-tabular small text-muted">${new Date(f.modifiedTimeUtc).toLocaleString()}</td>
                    <td class="text-end">
                        ${canPrint && canControl ? `<button class="btn btn-sm bbl-btn-primary py-0 px-2 me-1" data-ftp-action="print" data-path="${escapeHtml(f.fullPath)}">${escapeHtml(l('Console:BtnPrintFile'))}</button>` : ''}
                        ${!f.isDirectory ? `<button class="btn btn-sm btn-outline-danger py-0 px-2" data-ftp-action="delete" data-path="${escapeHtml(f.fullPath)}">${escapeHtml(l('Common:Delete'))}</button>` : ''}
                    </td>
                </tr>`;
            }).join('');
        } catch (err) {
            tbody.innerHTML = `<tr><td colspan="4" class="text-danger small py-2">${escapeHtml(l('Console:FtpLoadError'))}</td></tr>`;
        }
    }

    document.getElementById('BtnConnectMqtt')?.addEventListener('click', async () => {
        const t = await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/connect`, type: 'POST' });
        renderTelemetry(t);
        if (t.isPrinterOnline) {
            abp.notify.success(l('Console:NotifyConnectedOnline'));
        } else if (t.isMqttConnected) {
            abp.notify.warn(l('Console:NotifyConnectedOffline'));
        }
    });

    document.getElementById('BtnDisconnectMqtt')?.addEventListener('click', async () => {
        await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/disconnect`, type: 'POST' });
        abp.notify.info(l('Console:NotifyDisconnected'));
        await pollTelemetry(false);
    });

    document.getElementById('BtnForceRefresh')?.addEventListener('click', async () => {
        const t = await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/refresh`, type: 'POST' });
        renderTelemetry(t);
        if (t.isPrinterOnline) {
            abp.notify.success(l('Console:NotifyRefreshedOnline'));
        } else {
            abp.notify.warn(l('Console:NotifyRefreshedOffline'));
        }
    });

    document.getElementById('BtnToggleLight')?.addEventListener('click', async () => {
        await abp.ajax({
            url: `/api/bambulab-printer/runtime/${deviceId}/light`,
            type: 'POST',
            data: JSON.stringify({ turnOn: !currentLightOn })
        });
        setTimeout(() => pollTelemetry(false), 600);
    });

    document.getElementById('BtnRefreshSnapshot')?.addEventListener('click', refreshCameraSnapshot);
    document.getElementById('ToggleAutoCamera')?.addEventListener('change', function () {
        if (cameraTimer) {
            clearInterval(cameraTimer);
            cameraTimer = null;
        }
        if (this.checked) {
            refreshCameraSnapshot();
            cameraTimer = setInterval(refreshCameraSnapshot, 4000);
        }
    });

    document.getElementById('BtnPausePrint')?.addEventListener('click', async () => {
        await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/print/pause`, type: 'POST' });
        abp.notify.info(l('Console:NotifyPauseSent'));
    });
    document.getElementById('BtnResumePrint')?.addEventListener('click', async () => {
        await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/print/resume`, type: 'POST' });
        abp.notify.success(l('Console:NotifyResumeSent'));
    });
    document.getElementById('BtnStopPrint')?.addEventListener('click', async () => {
        const ok = await abp.message.confirm(l('Console:ConfirmStopPrint'));
        if (ok) {
            await abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/print/stop`, type: 'POST' });
            abp.notify.warn(l('Console:NotifyStopSent'));
        }
    });

    document.getElementById('BtnOpenSkipModal')?.addEventListener('click', () => skipModal?.show());
    document.getElementById('SkipObjectsForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        const raw = document.getElementById('InputSkipObjectIds').value;
        const ids = raw.split(',').map(s => parseInt(s.trim(), 10)).filter(n => !isNaN(n));
        if (ids.length === 0) return;
        await abp.ajax({
            url: `/api/bambulab-printer/runtime/${deviceId}/print/skip-objects`,
            type: 'POST',
            data: JSON.stringify({ objectIds: ids })
        });
        skipModal.hide();
        abp.notify.success(l('Console:NotifySkipSent'));
    });

    document.getElementById('SpeedLevelGroup')?.addEventListener('click', async e => {
        const btn = e.target.closest('button[data-speed]');
        if (!btn) return;
        await abp.ajax({
            url: `/api/bambulab-printer/runtime/${deviceId}/speed`,
            type: 'POST',
            data: JSON.stringify({ speedLevel: parseInt(btn.dataset.speed, 10) })
        });
        abp.notify.success(l('Console:NotifySpeedSent'));
    });

    document.querySelectorAll('button[data-temp-target]').forEach(btn => {
        btn.addEventListener('click', async () => {
            const target = btn.dataset.tempTarget;
            const inputId = btn.dataset.tempInput || `Input${target}Temp`;
            const input = document.getElementById(inputId);
            await abp.ajax({
                url: `/api/bambulab-printer/runtime/${deviceId}/temperature`,
                type: 'POST',
                data: JSON.stringify({ target, temperature: parseInt(input?.value, 10) || 0 })
            });
            abp.notify.success(l('Console:NotifyTempSent', resolveTempTargetLabel(target)));
        });
    });

    document.getElementById('BtnHomeAll')?.addEventListener('click', () =>
        abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/motion/home`, type: 'POST' })
            .then(() => abp.notify.info(l('Console:NotifyHomeSent'))));
    document.getElementById('BtnHomeCenter')?.addEventListener('click', () =>
        abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/motion/home`, type: 'POST' })
            .then(() => abp.notify.info(l('Console:NotifyHomeSent'))));

    document.querySelectorAll('button[data-axis]').forEach(btn => {
        btn.addEventListener('click', async () => {
            await abp.ajax({
                url: `/api/bambulab-printer/runtime/${deviceId}/motion/move`,
                type: 'POST',
                data: JSON.stringify({
                    axis: btn.dataset.axis,
                    deltaMillimeters: parseFloat(btn.dataset.delta),
                    feedrateMmPerMin: 3000
                })
            });
        });
    });

    document.getElementById('GcodeSendForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        const gcode = document.getElementById('InputRawGcode').value.trim();
        if (!gcode) return;
        await abp.ajax({
            url: `/api/bambulab-printer/runtime/${deviceId}/gcode`,
            type: 'POST',
            data: JSON.stringify({ gcode })
        });
        document.getElementById('InputRawGcode').value = '';
        abp.notify.success(l('Console:NotifyGcodeSent'));
    });

    document.getElementById('BtnUnloadFilament')?.addEventListener('click', () =>
        abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/filament/unload`, type: 'POST' })
            .then(() => abp.notify.info(l('Console:NotifyUnloadSent'))));
    document.getElementById('BtnResumeFilament')?.addEventListener('click', () =>
        abp.ajax({ url: `/api/bambulab-printer/runtime/${deviceId}/filament/resume`, type: 'POST' })
            .then(() => abp.notify.info(l('Console:NotifyFilamentResumeSent'))));

    document.getElementById('BtnLoadFtpFiles')?.addEventListener('click', loadFtpFiles);
    document.getElementById('SelectFtpDir')?.addEventListener('change', loadFtpFiles);

    document.getElementById('InputUploadPrintFile')?.addEventListener('change', async function () {
        if (!this.files || this.files.length === 0) return;
        const file = this.files[0];
        const formData = new FormData();
        formData.append('file', file);

        abp.notify.info(l('Console:NotifyUploadingFile', file.name));
        await fetch(`/api/bambulab-printer/runtime/${deviceId}/files/upload`, {
            method: 'POST',
            body: formData,
            headers: {
                'RequestVerificationToken': abp.security.antiForgery.getToken()
            }
        });
        this.value = '';
        abp.notify.success(l('Console:NotifyUploadCompleted'));
        await loadFtpFiles();
    });

    document.getElementById('FtpFilesBody')?.addEventListener('click', async e => {
        const btn = e.target.closest('button[data-ftp-action]');
        if (!btn) return;
        const path = btn.dataset.path;

        if (btn.dataset.ftpAction === 'delete') {
            const ok = await abp.message.confirm(l('Console:ConfirmDeleteFile', path));
            if (ok) {
                await abp.ajax({
                    url: `/api/bambulab-printer/runtime/${deviceId}/files?filePath=${encodeURIComponent(path)}`,
                    type: 'DELETE'
                });
                abp.notify.success(l('Console:NotifyFileDeleted'));
                await loadFtpFiles();
            }
        } else if (btn.dataset.ftpAction === 'print') {
            document.getElementById('PrintFileName').value = path;
            const previewArea = document.getElementById('PlatePreviewArea');
            previewArea.classList.add('d-none');
            previewArea.innerHTML = '';

            if (path.toLowerCase().endsWith('.3mf')) {
                try {
                    const plates = await abp.ajax({
                        url: `/api/bambulab-printer/runtime/${deviceId}/files/inspect-3mf?filePath=${encodeURIComponent(path)}`,
                        type: 'GET'
                    });
                    if (plates && plates.length > 0) {
                        const p = plates[0];
                        document.getElementById('PrintPlateNumber').value = p.plateNumber;
                        previewArea.classList.remove('d-none');
                        previewArea.innerHTML = `<div class="d-flex align-items-center gap-3 p-2 border rounded bg-light">
                            ${p.thumbnailBase64Png ? `<img src="data:image/png;base64,${p.thumbnailBase64Png}" style="width:72px;height:72px;object-fit:contain;" />` : ''}
                            <div class="small">
                                <div class="fw-semibold">${escapeHtml(l('Console:PlateSummaryTitle', p.name, plates.length))}</div>
                                <div class="text-muted bbl-tabular">${escapeHtml(l('Console:PlateSummaryMeta', p.totalWeightGrams.toFixed(1), Math.round(p.estimatedTimeSeconds / 60)))}</div>
                            </div>
                        </div>`;
                    }
                } catch {
                    // Fallback to manual plate selection
                }
            }
            startModal.show();
        }
    });

    document.getElementById('StartPrintForm')?.addEventListener('submit', async function (e) {
        e.preventDefault();
        await abp.ajax({
            url: `/api/bambulab-printer/runtime/${deviceId}/print/start`,
            type: 'POST',
            data: JSON.stringify({
                fileName: document.getElementById('PrintFileName').value,
                plateNumber: parseInt(document.getElementById('PrintPlateNumber').value, 10) || 1,
                useAms: document.getElementById('PrintUseAms').checked,
                bedLeveling: document.getElementById('PrintBedLeveling').checked,
                flowCalibration: document.getElementById('PrintFlowCali').checked,
                vibrationCalibration: false,
                timelapse: document.getElementById('PrintTimelapse').checked
            })
        });
        startModal.hide();
        abp.notify.success(l('Console:NotifyPrintStarted'));
        setTimeout(() => pollTelemetry(false), 1500);
    });

    pollTelemetry(true);
    setInterval(() => pollTelemetry(false), 4000);
    }

    const root = document.getElementById('BambuPrinterConsoleApp');
    if (root) {
        init(root);
    }
})();
