(function () {
    function init(modalEl) {
        const l = abp.localization.getResource('BambuLabPrinter');
    const bsModal = new bootstrap.Modal(modalEl);

    let currentSettings = null;
    let draftRules = new Map(); // key: `${state}::${providerNameLower}` -> { triggerState, providerName, isEnabled, customTemplate, parameters }
    let activeTemplateTextarea = null;
    let onSavedHook = null;
    let chipTooltips = [];

    function disposeChipTooltips() {
        chipTooltips.forEach(t => t.dispose());
        chipTooltips = [];
    }

    function escapeHtml(val) {
        const div = document.createElement('div');
        div.textContent = val ?? '';
        return div.innerHTML;
    }

    function parseStateValue(raw) {
        const num = Number(raw);
        return Number.isNaN(num) ? raw : num;
    }

    function ruleKey(state, providerName) {
        return `${state}::${String(providerName).toLowerCase()}`;
    }

    function syncDraftFromDom() {
        modalEl.querySelectorAll('.bbl-notify-rule-box').forEach(box => {
            const state = parseStateValue(box.dataset.state);
            const provider = box.dataset.provider;
            const key = ruleKey(state, provider);
            const entry = draftRules.get(key);
            if (!entry) return;

            const tplEl = box.querySelector('.bbl-notify-template');
            if (tplEl) {
                entry.customTemplate = tplEl.value;
            }

            const params = {};
            box.querySelectorAll('.bbl-notify-param-input').forEach(inp => {
                const pKey = inp.dataset.paramKey;
                if (pKey) {
                    params[pKey] = inp.value;
                }
            });
            box.querySelectorAll('.bbl-notify-param-multiselect').forEach(group => {
                const pKey = group.dataset.paramKey;
                if (pKey) {
                    const selected = [];
                    group.querySelectorAll('input[type="checkbox"]:checked').forEach(chk => {
                        if (chk.value) {
                            selected.push(chk.value);
                        }
                    });
                    params[pKey] = selected.join(',');
                }
            });
            entry.parameters = params;
        });
    }

    function renderStates() {
        const container = document.getElementById('NotifyStatesContainer');
        if (!currentSettings) {
            container.innerHTML = '';
            return;
        }

        const providers = currentSettings.availableProviders || [];
        const states = currentSettings.availableStates || [];

        container.innerHTML = states.map(st => {
            const togglesHtml = providers.map(p => {
                const key = ruleKey(st.state, p.name);
                const rule = draftRules.get(key);
                const checked = rule && rule.isEnabled ? 'checked' : '';
                const inputId = `NotifyToggle_${st.state}_${p.name.replace(/[^a-zA-Z0-9_-]/g, '_')}`;
                return `<div class="form-check form-switch mb-0">
                    <input class="form-check-input bbl-notify-provider-toggle"
                           type="checkbox"
                           id="${escapeHtml(inputId)}"
                           data-state="${st.state}"
                           data-provider="${escapeHtml(p.name)}"
                           ${checked} />
                    <label class="form-check-label small fw-medium"
                           for="${escapeHtml(inputId)}"
                           title="${escapeHtml(p.description || '')}">
                        ${escapeHtml(p.displayName)}
                    </label>
                </div>`;
            }).join('');

            const activeBoxesHtml = providers.map(p => {
                const key = ruleKey(st.state, p.name);
                const rule = draftRules.get(key);
                if (!rule || !rule.isEnabled) return '';

                let contentEditorHtml;
                if (p.supportsCustomContent) {
                    contentEditorHtml = `<div class="mt-2">
                        <label class="form-label small text-muted mb-1">${escapeHtml(l('Notification:CustomContentLabel'))}</label>
                        <textarea class="form-control form-control-sm bbl-notify-template"
                                  rows="2"
                                  maxlength="2000"
                                  placeholder="${escapeHtml(st.defaultTemplate)}">${escapeHtml(rule.customTemplate || '')}</textarea>
                    </div>`;
                } else {
                    contentEditorHtml = `<div class="small text-muted fst-italic mt-2">${escapeHtml(l('Notification:NoCustomContentHint'))}</div>`;
                }

                let paramsHtml = '';
                if (Array.isArray(p.parameters) && p.parameters.length > 0) {
                    paramsHtml = `<div class="row g-2 mt-1">` + p.parameters.map(param => {
                        const existingVal = (rule.parameters && rule.parameters[param.key]) || '';
                        const inputType = (param.inputType || (param.isSecret ? 'password' : 'text')).toLowerCase();
                        const options = Array.isArray(param.options) ? param.options : [];

                        if (inputType === 'multiselect') {
                            const selectedSet = new Set(
                                String(existingVal)
                                    .split(',')
                                    .map(s => s.trim().toLowerCase())
                                    .filter(Boolean)
                            );

                            let innerHtml;
                            if (options.length === 0) {
                                innerHtml = `<div class="alert alert-light border py-2 px-3 mb-0 small text-muted">${escapeHtml(param.emptyOptionsHint || param.placeholder || '-')}</div>`;
                            } else {
                                innerHtml = `<div class="d-flex flex-wrap gap-2 p-2 border rounded bg-white">` +
                                    options.map((opt, idx) => {
                                        const chkId = `NotifyMulti_${st.state}_${p.name.replace(/[^a-zA-Z0-9_-]/g, '_')}_${param.key}_${idx}`;
                                        const isChecked = selectedSet.has(String(opt.value).trim().toLowerCase()) ? 'checked' : '';
                                        return `<div class="form-check mb-0 me-2">
                                            <input class="form-check-input"
                                                   type="checkbox"
                                                   id="${escapeHtml(chkId)}"
                                                   value="${escapeHtml(opt.value)}"
                                                   ${isChecked} />
                                            <label class="form-check-label small" for="${escapeHtml(chkId)}">
                                                ${escapeHtml(opt.label)}
                                            </label>
                                        </div>`;
                                    }).join('') + `</div>`;
                            }

                            return `<div class="col-12 bbl-notify-param-multiselect"
                                         data-param-key="${escapeHtml(param.key)}"
                                         data-param-label="${escapeHtml(param.displayName)}"
                                         data-required="${param.isRequired ? 'true' : 'false'}">
                                <label class="form-label small text-muted mb-1">${escapeHtml(param.displayName)}${param.isRequired ? ' *' : ''}</label>
                                ${innerHtml}
                            </div>`;
                        }

                        if (inputType === 'select') {
                            const optsHtml = `<option value="">${escapeHtml(param.placeholder || '--')}</option>` +
                                options.map(opt => {
                                    const sel = String(opt.value).toLowerCase() === String(existingVal).toLowerCase() ? 'selected' : '';
                                    return `<option value="${escapeHtml(opt.value)}" ${sel}>${escapeHtml(opt.label)}</option>`;
                                }).join('');
                            return `<div class="col-sm-6">
                                <label class="form-label small text-muted mb-1">${escapeHtml(param.displayName)}${param.isRequired ? ' *' : ''}</label>
                                <select class="form-select form-select-sm bbl-notify-param-input"
                                        data-param-key="${escapeHtml(param.key)}"
                                        ${param.isRequired ? 'required' : ''}>
                                    ${optsHtml}
                                </select>
                            </div>`;
                        }

                        return `<div class="col-sm-6">
                            <label class="form-label small text-muted mb-1">${escapeHtml(param.displayName)}${param.isRequired ? ' *' : ''}</label>
                            <input type="${inputType === 'password' || param.isSecret ? 'password' : 'text'}"
                                   class="form-control form-control-sm bbl-notify-param-input"
                                   data-param-key="${escapeHtml(param.key)}"
                                   placeholder="${escapeHtml(param.placeholder || '')}"
                                   value="${escapeHtml(existingVal)}"
                                   ${param.isRequired ? 'required' : ''} />
                        </div>`;
                    }).join('') + `</div>`;
                }

                return `<div class="bbl-notify-rule-box mt-2"
                             data-state="${st.state}"
                             data-provider="${escapeHtml(p.name)}">
                    <div class="d-flex justify-content-between align-items-center gap-2">
                        <div>
                            <span class="bbl-pill">${escapeHtml(p.displayName)}</span>
                            ${p.description ? `<span class="small text-muted ms-1">${escapeHtml(p.description)}</span>` : ''}
                        </div>
                        <button type="button"
                                class="btn btn-sm btn-outline-secondary bbl-btn-test-notify"
                                data-state="${st.state}"
                                data-provider="${escapeHtml(p.name)}"
                                data-provider-label="${escapeHtml(p.displayName)}">
                            ${escapeHtml(l('Notification:BtnTestSend'))}
                        </button>
                    </div>
                    ${paramsHtml}
                    ${contentEditorHtml}
                </div>`;
            }).join('');

            return `<div class="bbl-notify-state-card">
                <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
                    <div class="fw-semibold">${escapeHtml(st.displayName)}</div>
                    <div class="d-flex flex-wrap gap-3 align-items-center">${togglesHtml}</div>
                </div>
                ${activeBoxesHtml || `<div class="small text-muted mt-1">${escapeHtml(l('Notification:UncheckedHint'))}</div>`}
            </div>`;
        }).join('');
    }

    async function openModal(deviceId, onSaved) {
        onSavedHook = typeof onSaved === 'function' ? onSaved : null;
        activeTemplateTextarea = null;

        const settings = await abp.ajax({
            url: `/api/bambulab-printer/devices/${deviceId}/notifications`,
            type: 'GET'
        });

        currentSettings = settings;
        document.getElementById('NotifyDeviceId').value = settings.deviceId;
        document.getElementById('NotifyDeviceConcurrencyStamp').value = settings.concurrencyStamp;
        document.getElementById('NotifyModalTitle').textContent = l('Notification:ModalTitle', settings.deviceName);

        const autoBanner = document.getElementById('NotifyAutoConnectBanner');
        const autoCheck = document.getElementById('CheckNotifyEnableAutoConnect');
        if (!settings.autoConnect && settings.isDeviceEnabled) {
            autoBanner.classList.remove('d-none');
            autoCheck.checked = true;
        } else {
            autoBanner.classList.add('d-none');
            autoCheck.checked = false;
        }

        disposeChipTooltips();
        const chipsContainer = document.getElementById('NotifyPlaceholderChips');
        chipsContainer.innerHTML = (settings.templatePlaceholders || []).map(ph => {
            const varName = String(ph).replace(/^\{|\}$/g, '');
            const descKey = `Notification:PlaceholderDesc:${varName}`;
            const localizedDesc = l(descKey);
            const tipText = localizedDesc && localizedDesc !== descKey ? localizedDesc : ph;
            return `<button type="button"
                            class="bbl-var-chip bbl-tabular"
                            data-placeholder="${escapeHtml(ph)}"
                            data-bs-toggle="tooltip"
                            data-bs-placement="top"
                            title="${escapeHtml(tipText)}">${escapeHtml(ph)}</button>`;
        }).join('');

        if (window.bootstrap && bootstrap.Tooltip) {
            chipsContainer.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(el => {
                chipTooltips.push(new bootstrap.Tooltip(el, {
                    container: modalEl,
                    trigger: 'hover'
                }));
            });
        }

        draftRules = new Map();
        (settings.rules || []).forEach(r => {
            draftRules.set(ruleKey(r.triggerState, r.providerName), {
                triggerState: r.triggerState,
                providerName: r.providerName,
                isEnabled: r.isEnabled,
                customTemplate: r.customTemplate || '',
                parameters: Object.assign({}, r.parameters || {})
            });
        });

        renderStates();
        bsModal.show();
    }

    modalEl.addEventListener('hidden.bs.modal', () => {
        disposeChipTooltips();
    });

    modalEl.addEventListener('focusin', e => {
        if (e.target && e.target.classList.contains('bbl-notify-template')) {
            activeTemplateTextarea = e.target;
        }
    });

    modalEl.addEventListener('change', e => {
        if (e.target && e.target.classList.contains('bbl-notify-provider-toggle')) {
            syncDraftFromDom();
            const state = parseStateValue(e.target.dataset.state);
            const providerName = e.target.dataset.provider;
            const key = ruleKey(state, providerName);
            const existing = draftRules.get(key) || {
                triggerState: state,
                providerName: providerName,
                isEnabled: false,
                customTemplate: '',
                parameters: {}
            };
            existing.isEnabled = e.target.checked;
            draftRules.set(key, existing);
            renderStates();
        }
    });

    modalEl.addEventListener('click', async e => {
        const chip = e.target.closest('.bbl-var-chip');
        if (chip) {
            const token = chip.dataset.placeholder || '';
            const target = activeTemplateTextarea && modalEl.contains(activeTemplateTextarea)
                ? activeTemplateTextarea
                : modalEl.querySelector('.bbl-notify-template');
            if (target) {
                const start = target.selectionStart ?? target.value.length;
                const end = target.selectionEnd ?? target.value.length;
                target.value = target.value.slice(0, start) + token + target.value.slice(end);
                target.focus();
                const nextPos = start + token.length;
                target.setSelectionRange(nextPos, nextPos);
            }
            return;
        }

        const testBtn = e.target.closest('.bbl-btn-test-notify');
        if (testBtn) {
            syncDraftFromDom();
            const deviceId = document.getElementById('NotifyDeviceId').value;
            const state = parseStateValue(testBtn.dataset.state);
            const providerName = testBtn.dataset.provider;
            const providerLabel = testBtn.dataset.providerLabel || providerName;
            const entry = draftRules.get(ruleKey(state, providerName));

            testBtn.disabled = true;
            try {
                await abp.ajax({
                    url: `/api/bambulab-printer/devices/${deviceId}/notifications/test`,
                    type: 'POST',
                    data: JSON.stringify({
                        triggerState: state,
                        providerName: providerName,
                        customTemplate: entry ? (entry.customTemplate || null) : null,
                        parameters: entry ? (entry.parameters || {}) : {}
                    })
                });
                abp.notify.success(l('Notification:NotifyTestSent', providerLabel));
            } finally {
                testBtn.disabled = false;
            }
        }
    });

        document.getElementById('DeviceNotificationsForm').addEventListener('submit', async e => {
        e.preventDefault();
        syncDraftFromDom();

        for (const group of modalEl.querySelectorAll('.bbl-notify-param-multiselect[data-required="true"]')) {
            if (group.querySelectorAll('input[type="checkbox"]:checked').length === 0) {
                const label = group.dataset.paramLabel || group.dataset.paramKey || '';
                abp.notify.warn(`${label}: ${l('Notification:RequiredParamMissing')}`);
                return;
            }
        }

        const deviceId = document.getElementById('NotifyDeviceId').value;
        const stamp = document.getElementById('NotifyDeviceConcurrencyStamp').value;
        const autoBannerVisible = !document.getElementById('NotifyAutoConnectBanner').classList.contains('d-none');
        const enableAutoConnect = autoBannerVisible && document.getElementById('CheckNotifyEnableAutoConnect').checked;

        const rulesPayload = [];
        draftRules.forEach(rule => {
            if (rule.isEnabled) {
                rulesPayload.push({
                    triggerState: rule.triggerState,
                    providerName: rule.providerName,
                    isEnabled: true,
                    customTemplate: rule.customTemplate && rule.customTemplate.trim() ? rule.customTemplate.trim() : null,
                    parameters: rule.parameters || {}
                });
            }
        });

        const saveBtn = document.getElementById('BtnSaveNotifications');
        saveBtn.disabled = true;
        try {
            const saved = await abp.ajax({
                url: `/api/bambulab-printer/devices/${deviceId}/notifications`,
                type: 'PUT',
                data: JSON.stringify({
                    enableAutoConnect: enableAutoConnect ? true : null,
                    rules: rulesPayload,
                    concurrencyStamp: stamp
                })
            });

            document.getElementById('NotifyDeviceConcurrencyStamp').value = saved.concurrencyStamp;
            bsModal.hide();
            abp.notify.success(l('Notification:NotifySaved'));
            if (onSavedHook) {
                await onSavedHook(saved);
            }
        } finally {
            saveBtn.disabled = false;
        }
    });

    const consoleTriggerBtn = document.getElementById('BtnOpenConsoleNotifications');
    if (consoleTriggerBtn) {
        consoleTriggerBtn.addEventListener('click', () => {
            const devId = consoleTriggerBtn.dataset.deviceId;
            if (devId) {
                openModal(devId);
            }
        });
    }

    window.bambuNotificationModal = {
        open: openModal
    };
    }

    const modalEl = document.getElementById('DeviceNotificationsModal');
    if (modalEl) {
        init(modalEl);
    }
})();
