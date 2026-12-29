(function () {
    function init(modalEl) {
        const l = abp.localization.getResource('BambuLabPrinter');
        const bsModal = new bootstrap.Modal(modalEl);

        const DEFAULT_START_TIME = '08:00';
        const DEFAULT_END_TIME = '22:00';
        const DEFAULT_CRON = '* 8-21 * * *';
        const PRINT_PROGRESS_STATE = 7;
        const DEFAULT_PROGRESS_THRESHOLDS = [25, 50, 75];

        const COMMON_TIMEZONES = [
            'Asia/Shanghai',
            'Asia/Hong_Kong',
            'Asia/Taipei',
            'Asia/Singapore',
            'Asia/Tokyo',
            'Asia/Seoul',
            'UTC',
            'Europe/London',
            'Europe/Berlin',
            'Europe/Paris',
            'America/New_York',
            'America/Chicago',
            'America/Denver',
            'America/Los_Angeles',
            'Australia/Sydney'
        ];

        const MONTH_ALIASES = {
            JAN: 1, FEB: 2, MAR: 3, APR: 4, MAY: 5, JUN: 6,
            JUL: 7, AUG: 8, SEP: 9, OCT: 10, NOV: 11, DEC: 12
        };

        const DOW_ALIASES = {
            SUN: 0, MON: 1, TUE: 2, WED: 3, THU: 4, FRI: 5, SAT: 6
        };

        let currentSettings = null;
        let draftRules = new Map();
        let selectedState = null;
        let activeTemplateTextarea = null;
        let onSavedHook = null;
        let chipTooltips = [];

        function getBrowserTimeZoneId() {
            try {
                const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
                return tz && typeof tz === 'string' ? tz.trim() : '';
            } catch {
                return '';
            }
        }

        function getDefaultTimeZoneId() {
            const browserTz = getBrowserTimeZoneId();
            if (browserTz) {
                return browserTz;
            }
            if (currentSettings && currentSettings.serverTimeZoneId) {
                return currentSettings.serverTimeZoneId;
            }
            return 'UTC';
        }

        function buildTimeZoneChoices(extraTz) {
            const seen = new Set();
            const list = [];

            function addTz(id) {
                if (!id || typeof id !== 'string') {
                    return;
                }
                const trimmed = id.trim();
                if (!trimmed) {
                    return;
                }
                const key = trimmed.toLowerCase();
                if (!seen.has(key)) {
                    seen.add(key);
                    list.push(trimmed);
                }
            }

            addTz(extraTz);
            addTz(getBrowserTimeZoneId());
            if (currentSettings && currentSettings.serverTimeZoneId) {
                addTz(currentSettings.serverTimeZoneId);
            }
            COMMON_TIMEZONES.forEach(addTz);
            return list;
        }

        function disposeChipTooltips() {
            chipTooltips.forEach(t => t.dispose());
            chipTooltips = [];
        }

        function escapeHtml(val) {
            const div = document.createElement('div');
            div.textContent = val ?? '';
            return div.innerHTML;
        }

        function sanitizeIdToken(val) {
            return String(val ?? '').replace(/[^a-zA-Z0-9_-]/g, '_');
        }

        function parseStateValue(raw) {
            const num = Number(raw);
            return Number.isNaN(num) ? raw : num;
        }

        function ruleKey(state, providerName) {
            return `${state}::${String(providerName).toLowerCase()}`;
        }

        function isPrintProgressState(stateOrMeta) {
            if (stateOrMeta && typeof stateOrMeta === 'object') {
                return stateOrMeta.state === PRINT_PROGRESS_STATE || stateOrMeta.stateCode === 'PrintProgress';
            }
            return parseStateValue(stateOrMeta) === PRINT_PROGRESS_STATE || stateOrMeta === 'PrintProgress';
        }

        function normalizeProgressThresholds(values) {
            if (!Array.isArray(values)) {
                return [];
            }
            const unique = new Set();
            values.forEach(v => {
                const num = Number(v);
                if (Number.isInteger(num) && num >= 1 && num <= 100) {
                    unique.add(num);
                }
            });
            return Array.from(unique).sort((a, b) => a - b);
        }

        function parseProgressThresholdsInput(rawText) {
            if (!rawText || typeof rawText !== 'string') {
                return { ok: true, values: [] };
            }
            const tokens = rawText
                .split(/[,;，；、\s]+/)
                .map(s => s.trim())
                .filter(Boolean);

            if (tokens.length === 0) {
                return { ok: true, values: [] };
            }

            const parsed = [];
            for (const rawToken of tokens) {
                const cleaned = rawToken.endsWith('%')
                    ? rawToken.slice(0, -1).trim()
                    : rawToken;
                if (!/^\d+$/.test(cleaned)) {
                    return { ok: false, invalidToken: rawToken };
                }
                const num = Number(cleaned);
                if (!Number.isInteger(num) || num < 1 || num > 100) {
                    return { ok: false, invalidToken: rawToken };
                }
                parsed.push(num);
            }

            return { ok: true, values: normalizeProgressThresholds(parsed) };
        }

        function renderProgressThresholdTagsHtml(thresholds) {
            const list = normalizeProgressThresholds(thresholds);
            if (list.length === 0) {
                return `<span class="small text-muted fst-italic">${escapeHtml(l('Notification:ProgressThresholdsEmpty'))}</span>`;
            }

            return list.map(pct => `<span class="bbl-notify-progress-tag bbl-tabular">
                <span>${pct}%</span>
                <button type="button"
                        class="bbl-notify-progress-tag-remove"
                        data-remove-progress="${pct}"
                        aria-label="${escapeHtml(l('Common:Remove'))} ${pct}%">&times;</button>
            </span>`).join('');
        }

        function refreshBoxProgressTagsDom(box, entry) {
            if (!box || !entry) {
                return;
            }
            const tagsContainer = box.querySelector('.bbl-notify-progress-tags');
            if (tagsContainer) {
                tagsContainer.innerHTML = renderProgressThresholdTagsHtml(entry.progressThresholds);
            }
        }

        function commitProgressInputFromBox(box, notifyOnError) {
            if (!box) {
                return true;
            }
            const state = parseStateValue(box.dataset.state);
            const provider = box.dataset.provider;
            const entry = draftRules.get(ruleKey(state, provider));
            const inputEl = box.querySelector('.bbl-notify-progress-input');
            if (!entry || !inputEl) {
                return true;
            }

            const raw = (inputEl.value || '').trim();
            if (!raw) {
                entry.pendingProgressInput = '';
                return true;
            }

            const parsed = parseProgressThresholdsInput(raw);
            if (!parsed.ok) {
                entry.pendingProgressInput = raw;
                if (notifyOnError) {
                    inputEl.focus();
                    abp.notify.warn(l('Notification:InvalidProgressThreshold', parsed.invalidToken));
                }
                return false;
            }

            entry.progressThresholds = normalizeProgressThresholds((entry.progressThresholds || []).concat(parsed.values));
            entry.pendingProgressInput = '';
            inputEl.value = '';
            refreshBoxProgressTagsDom(box, entry);
            return true;
        }

        function parseHhMm(raw) {
            if (!raw || typeof raw !== 'string') {
                return null;
            }
            const match = /^([01]?\d|2[0-3]):([0-5]\d)(?::00)?$/.exec(raw.trim());
            if (!match) {
                return null;
            }
            return {
                hour: Number(match[1]),
                minute: Number(match[2])
            };
        }

        function isOvernightRange(startRaw, endRaw) {
            const s = parseHhMm(startRaw);
            const e = parseHhMm(endRaw);
            if (!s || !e) {
                return false;
            }
            return (s.hour * 60 + s.minute) > (e.hour * 60 + e.minute);
        }

        function formatCompactIntList(sortedValues) {
            if (!sortedValues.length) {
                return '';
            }
            const parts = [];
            let rangeStart = sortedValues[0];
            let prev = sortedValues[0];

            for (let i = 1; i <= sortedValues.length; i++) {
                if (i < sortedValues.length && sortedValues[i] === prev + 1) {
                    prev = sortedValues[i];
                    continue;
                }
                parts.push(rangeStart === prev ? String(rangeStart) : `${rangeStart}-${prev}`);
                if (i < sortedValues.length) {
                    rangeStart = sortedValues[i];
                    prev = sortedValues[i];
                }
            }
            return parts.join(',');
        }

        function buildDailyWindowCron(startRaw, endRaw) {
            const start = parseHhMm(startRaw);
            const end = parseHhMm(endRaw);
            if (!start || !end) {
                return null;
            }
            const startMin = start.hour * 60 + start.minute;
            const endMin = end.hour * 60 + end.minute;
            if (startMin === endMin) {
                return null;
            }

            const active = new Array(1440).fill(false);
            if (startMin < endMin) {
                for (let m = startMin; m < endMin; m++) {
                    active[m] = true;
                }
            } else {
                for (let m = startMin; m < 1440; m++) {
                    active[m] = true;
                }
                for (let m = 0; m < endMin; m++) {
                    active[m] = true;
                }
            }

            const fullHours = [];
            const partialClauses = [];
            for (let h = 0; h < 24; h++) {
                const mins = [];
                for (let m = 0; m < 60; m++) {
                    if (active[h * 60 + m]) {
                        mins.push(m);
                    }
                }
                if (mins.length === 0) {
                    continue;
                }
                if (mins.length === 60) {
                    fullHours.push(h);
                } else {
                    partialClauses.push({ hour: h, clause: `${formatCompactIntList(mins)} ${h} * * *` });
                }
            }

            const result = [];
            const startPartial = partialClauses.find(p => p.hour === start.hour);
            if (startPartial) {
                result.push(startPartial.clause);
            }
            if (fullHours.length > 0) {
                result.push(`* ${formatCompactIntList(fullHours)} * * *`);
            }
            partialClauses.forEach(p => {
                if (p.hour !== start.hour) {
                    result.push(p.clause);
                }
            });

            return result.length > 0 ? result.join('; ') : null;
        }

        function parseCronValue(text, min, max, aliases) {
            if (!text) {
                return null;
            }
            const upper = text.toUpperCase();
            if (aliases && Object.prototype.hasOwnProperty.call(aliases, upper)) {
                const mapped = aliases[upper];
                return mapped >= min && mapped <= max ? mapped : null;
            }
            if (!/^\d+$/.test(text)) {
                return null;
            }
            const num = Number(text);
            return num >= min && num <= max ? num : null;
        }

        function parseCronField(token, min, max, aliases, mapSevenToZero) {
            if (!token) {
                return null;
            }
            const values = new Set();
            const isWildcard = token === '*';
            const segments = token.split(',');

            for (const seg of segments) {
                if (!seg) {
                    return null;
                }
                let step = 1;
                let rangePart = seg;
                const slashParts = seg.split('/');
                if (slashParts.length > 2) {
                    return null;
                }
                if (slashParts.length === 2) {
                    rangePart = slashParts[0];
                    if (!/^\d+$/.test(slashParts[1])) {
                        return null;
                    }
                    step = Number(slashParts[1]);
                    if (step <= 0) {
                        return null;
                    }
                }

                let start;
                let end;
                if (rangePart === '*') {
                    start = min;
                    end = max;
                } else if (rangePart.includes('-')) {
                    const dashParts = rangePart.split('-');
                    if (dashParts.length !== 2) {
                        return null;
                    }
                    start = parseCronValue(dashParts[0], min, max, aliases);
                    end = parseCronValue(dashParts[1], min, max, aliases);
                    if (start === null || end === null || start > end) {
                        return null;
                    }
                } else {
                    start = parseCronValue(rangePart, min, max, aliases);
                    if (start === null) {
                        return null;
                    }
                    end = slashParts.length === 2 ? max : start;
                }

                for (let v = start; v <= end; v += step) {
                    values.add(mapSevenToZero && v === 7 ? 0 : v);
                }
            }

            return values.size > 0 ? { values, isWildcard } : null;
        }

        function parseScheduleCron(rawSchedule) {
            if (!rawSchedule || typeof rawSchedule !== 'string') {
                return null;
            }
            const rawParts = rawSchedule
                .split(/[;\r\n]+/)
                .map(s => s.trim())
                .filter(Boolean);

            if (rawParts.length === 0 || rawParts.length > 16) {
                return null;
            }

            const clauses = [];
            const normalizedClauses = [];

            for (const part of rawParts) {
                const fields = part.split(/\s+/).filter(Boolean);
                if (fields.length !== 5) {
                    return null;
                }
                const fMin = parseCronField(fields[0], 0, 59, null, false);
                const fHour = parseCronField(fields[1], 0, 23, null, false);
                const fDom = parseCronField(fields[2], 1, 31, null, false);
                const fMon = parseCronField(fields[3], 1, 12, MONTH_ALIASES, false);
                const fDow = parseCronField(fields[4], 0, 7, DOW_ALIASES, true);

                if (!fMin || !fHour || !fDom || !fMon || !fDow) {
                    return null;
                }

                clauses.push({ fMin, fHour, fDom, fMon, fDow });
                normalizedClauses.push(fields.join(' '));
            }

            const normalized = normalizedClauses.join('; ');
            if (normalized.length > 256) {
                return null;
            }

            return { clauses, normalized };
        }

        function tryExtractDailyWindowFromCron(rawSchedule) {
            const parsed = parseScheduleCron(rawSchedule);
            if (!parsed) {
                return null;
            }

            const active = new Array(1440).fill(false);
            for (const cl of parsed.clauses) {
                if (!cl.fDom.isWildcard || !cl.fMon.isWildcard || !cl.fDow.isWildcard) {
                    return null;
                }
                cl.fHour.values.forEach(h => {
                    cl.fMin.values.forEach(m => {
                        active[h * 60 + m] = true;
                    });
                });
            }

            let transitions = 0;
            let startMin = -1;
            let endMin = -1;

            for (let i = 0; i < 1440; i++) {
                const prev = active[(i + 1439) % 1440];
                const curr = active[i];
                if (prev !== curr) {
                    transitions++;
                    if (!prev && curr) {
                        startMin = i;
                    } else {
                        endMin = i;
                    }
                }
            }

            if (transitions !== 2 || startMin < 0 || endMin < 0) {
                return null;
            }

            const startHh = String(Math.floor(startMin / 60)).padStart(2, '0');
            const startMm = String(startMin % 60).padStart(2, '0');
            const endHh = String(Math.floor(endMin / 60)).padStart(2, '0');
            const endMm = String(endMin % 60).padStart(2, '0');
            return {
                start: `${startHh}:${startMm}`,
                end: `${endHh}:${endMm}`
            };
        }

        function countEnabledProvidersForState(state, providers) {
            let count = 0;
            providers.forEach(p => {
                const entry = draftRules.get(ruleKey(state, p.name));
                if (entry && entry.isEnabled) {
                    count++;
                }
            });
            return count;
        }

        function syncDraftFromDom() {
            modalEl.querySelectorAll('.bbl-notify-rule-box').forEach(box => {
                const state = parseStateValue(box.dataset.state);
                const provider = box.dataset.provider;
                const key = ruleKey(state, provider);
                const entry = draftRules.get(key);
                if (!entry) {
                    return;
                }

                const tplEl = box.querySelector('.bbl-notify-template');
                if (tplEl) {
                    entry.customTemplate = tplEl.value;
                }

                const modeEl = box.querySelector('.bbl-notify-time-mode:checked');
                if (modeEl) {
                    entry.timeMode = modeEl.value;
                }

                const startEl = box.querySelector('.bbl-notify-time-start');
                if (startEl) {
                    entry.activeStartTime = startEl.value;
                }

                const endEl = box.querySelector('.bbl-notify-time-end');
                if (endEl) {
                    entry.activeEndTime = endEl.value;
                }

                const cronEl = box.querySelector('.bbl-notify-cron-input');
                if (cronEl) {
                    entry.cronExpression = cronEl.value;
                }

                const tzEl = box.querySelector('.bbl-notify-timezone');
                if (tzEl && tzEl.value) {
                    entry.timeZoneId = tzEl.value;
                }

                const progressInpEl = box.querySelector('.bbl-notify-progress-input');
                if (progressInpEl) {
                    entry.pendingProgressInput = progressInpEl.value;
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

        function renderTabsNav(states, providers) {
            const navEl = document.getElementById('NotifyStateTabsNav');
            if (!navEl) {
                return;
            }

            navEl.innerHTML = states.map(st => {
                const isActive = st.state === selectedState;
                const enabledCount = countEnabledProvidersForState(st.state, providers);
                const badgeText = enabledCount > 0
                    ? String(enabledCount)
                    : l('Notification:StateTabSummaryAllOff');
                const badgeClass = enabledCount > 0
                    ? 'bbl-notify-tab-badge is-on bbl-tabular'
                    : 'bbl-notify-tab-badge';

                return `<button type="button"
                                class="bbl-notify-tab-btn ${isActive ? 'active' : ''}"
                                id="NotifyStateTab_${st.state}"
                                role="tab"
                                data-state="${st.state}"
                                aria-controls="NotifyStatePane_${st.state}"
                                aria-selected="${isActive ? 'true' : 'false'}"
                                tabindex="${isActive ? '0' : '-1'}">
                    <span class="text-truncate">${escapeHtml(st.displayName)}</span>
                    <span class="${badgeClass}">${escapeHtml(badgeText)}</span>
                </button>`;
            }).join('');
        }

        function renderProviderRuleBox(st, p, rule) {
            const safeProviderId = sanitizeIdToken(p.name);
            const timeMode = rule.timeMode || 'allday';
            const isAllDay = timeMode === 'allday';
            const isCustomRange = timeMode === 'custom';
            const isCustomCron = timeMode === 'cron';

            const startVal = rule.activeStartTime || DEFAULT_START_TIME;
            const endVal = rule.activeEndTime || DEFAULT_END_TIME;
            const compiledPreview = buildDailyWindowCron(startVal, endVal) || '--';
            const cronVal = rule.cronExpression || compiledPreview;
            const overnight = isCustomRange && isOvernightRange(startVal, endVal);

            const selectedTz = rule.timeZoneId || getDefaultTimeZoneId();
            const tzChoices = buildTimeZoneChoices(selectedTz);
            const tzOptionsHtml = tzChoices.map(tz => {
                const isSel = tz.toLowerCase() === selectedTz.toLowerCase() ? 'selected' : '';
                return `<option value="${escapeHtml(tz)}" ${isSel}>${escapeHtml(tz)}</option>`;
            }).join('');

            const modeName = `NotifyTimeMode_${st.state}_${safeProviderId}`;
            const allDayRadioId = `NotifyAllDay_${st.state}_${safeProviderId}`;
            const customRadioId = `NotifyCustomTime_${st.state}_${safeProviderId}`;
            const cronRadioId = `NotifyCronTime_${st.state}_${safeProviderId}`;

            const activeTimeHtml = `<div class="bbl-notify-time-bar">
                <div class="d-flex flex-wrap align-items-center justify-content-between gap-2">
                    <div class="d-flex flex-wrap align-items-center gap-3">
                        <span class="small fw-semibold text-muted">${escapeHtml(l('Notification:ActiveTimeLabel'))}</span>
                        <div class="form-check form-check-inline mb-0">
                            <input class="form-check-input bbl-notify-time-mode"
                                   type="radio"
                                   name="${escapeHtml(modeName)}"
                                   id="${escapeHtml(allDayRadioId)}"
                                   value="allday"
                                   ${isAllDay ? 'checked' : ''} />
                            <label class="form-check-label small" for="${escapeHtml(allDayRadioId)}">
                                ${escapeHtml(l('Notification:ActiveTimeAllDay'))}
                            </label>
                        </div>
                        <div class="form-check form-check-inline mb-0">
                            <input class="form-check-input bbl-notify-time-mode"
                                   type="radio"
                                   name="${escapeHtml(modeName)}"
                                   id="${escapeHtml(customRadioId)}"
                                   value="custom"
                                   ${isCustomRange ? 'checked' : ''} />
                            <label class="form-check-label small" for="${escapeHtml(customRadioId)}">
                                ${escapeHtml(l('Notification:ActiveTimeCustom'))}
                            </label>
                        </div>
                        <div class="form-check form-check-inline mb-0">
                            <input class="form-check-input bbl-notify-time-mode"
                                   type="radio"
                                   name="${escapeHtml(modeName)}"
                                   id="${escapeHtml(cronRadioId)}"
                                   value="cron"
                                   ${isCustomCron ? 'checked' : ''} />
                            <label class="form-check-label small" for="${escapeHtml(cronRadioId)}">
                                ${escapeHtml(l('Notification:ActiveTimeCron'))}
                            </label>
                        </div>
                    </div>

                    <div class="d-flex align-items-center gap-2 bbl-notify-tz-group ${isAllDay ? 'd-none' : ''}">
                        <span class="small text-muted">${escapeHtml(l('Notification:ActiveTimeZoneLabel'))}</span>
                        <select class="form-select form-select-sm bbl-tabular bbl-notify-tz-select bbl-notify-timezone">
                            ${tzOptionsHtml}
                        </select>
                    </div>
                </div>

                <div class="mt-2 pt-2 border-top bbl-notify-time-controls ${isCustomRange ? '' : 'd-none'}">
                    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2">
                        <div class="d-flex flex-wrap align-items-center gap-2">
                            <input type="time"
                                   class="form-control form-control-sm bbl-tabular bbl-notify-time-input bbl-notify-time-start"
                                   value="${escapeHtml(startVal)}"
                                   step="60" />
                            <span class="small text-muted">${escapeHtml(l('Notification:ActiveTimeTo'))}</span>
                            <input type="time"
                                   class="form-control form-control-sm bbl-tabular bbl-notify-time-input bbl-notify-time-end"
                                   value="${escapeHtml(endVal)}"
                                   step="60" />
                            <span class="bbl-pill bbl-pill-warn bbl-notify-overnight-badge ${overnight ? '' : 'd-none'}">
                                ${escapeHtml(l('Notification:ActiveTimeNextDayBadge'))}
                            </span>
                        </div>
                        <span class="bbl-notify-cron-preview bbl-tabular">
                            <span>${escapeHtml(l('Notification:ActiveCronPreviewPrefix'))}</span>
                            <code class="bbl-notify-cron-preview-code">${escapeHtml(compiledPreview)}</code>
                        </span>
                    </div>
                    <div class="small text-muted mt-1">
                        ${escapeHtml(l('Notification:ActiveTimeHint'))}
                    </div>
                </div>

                <div class="mt-2 pt-2 border-top bbl-notify-cron-controls ${isCustomCron ? '' : 'd-none'}">
                    <div class="row g-2 align-items-center">
                        <div class="col-md-7">
                            <input type="text"
                                   class="form-control form-control-sm bbl-tabular bbl-notify-cron-input"
                                   maxlength="256"
                                   placeholder="${escapeHtml(l('Notification:ActiveCronPlaceholder'))}"
                                   value="${escapeHtml(cronVal === '--' ? DEFAULT_CRON : cronVal)}" />
                        </div>
                        <div class="col-md-5 d-flex flex-wrap gap-1">
                            <button type="button" class="bbl-var-chip bbl-cron-preset" data-cron="* 8-21 * * *">
                                ${escapeHtml(l('Notification:ActiveCronPresetDaytime'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-cron-preset" data-cron="* 9-17 * * 1-5">
                                ${escapeHtml(l('Notification:ActiveCronPresetWorkday'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-cron-preset" data-cron="* * * * 0,6">
                                ${escapeHtml(l('Notification:ActiveCronPresetWeekend'))}
                            </button>
                        </div>
                    </div>
                    <div class="small text-muted mt-1">
                        ${escapeHtml(l('Notification:ActiveCronHint'))}
                    </div>
                </div>
            </div>`;

            let contentEditorHtml;
            if (p.supportsCustomContent) {
                contentEditorHtml = `<div class="mt-3">
                    <label class="form-label small text-muted mb-1">${escapeHtml(l('Notification:CustomContentLabel'))}</label>
                    <textarea class="form-control form-control-sm bbl-notify-template"
                              rows="3"
                              maxlength="2000"
                              placeholder="${escapeHtml(st.defaultTemplate)}">${escapeHtml(rule.customTemplate || '')}</textarea>
                </div>`;
            } else {
                contentEditorHtml = `<div class="small text-muted fst-italic mt-3">${escapeHtml(l('Notification:NoCustomContentHint'))}</div>`;
            }

            let paramsHtml = '';
            if (Array.isArray(p.parameters) && p.parameters.length > 0) {
                paramsHtml = `<div class="row g-3 mt-1">` + p.parameters.map(param => {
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
                                    const chkId = `NotifyMulti_${st.state}_${safeProviderId}_${sanitizeIdToken(param.key)}_${idx}`;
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
                        return `<div class="col-md-6">
                            <label class="form-label small text-muted mb-1">${escapeHtml(param.displayName)}${param.isRequired ? ' *' : ''}</label>
                            <select class="form-select form-select-sm bbl-notify-param-input"
                                    data-param-key="${escapeHtml(param.key)}"
                                    ${param.isRequired ? 'required' : ''}>
                                ${optsHtml}
                            </select>
                        </div>`;
                    }

                    return `<div class="col-md-6">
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

            let progressThresholdsHtml = '';
            if (isPrintProgressState(st)) {
                const thresholds = normalizeProgressThresholds(rule.progressThresholds || []);
                const pendingInput = rule.pendingProgressInput || '';
                progressThresholdsHtml = `<div class="bbl-notify-progress-bar">
                    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2">
                        <span class="small fw-semibold text-muted">${escapeHtml(l('Notification:ProgressThresholdsLabel'))} *</span>
                        <div class="d-flex flex-wrap align-items-center gap-1">
                            <button type="button" class="bbl-var-chip bbl-progress-preset" data-progress-preset="50">
                                ${escapeHtml(l('Notification:ProgressPresetHalf'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-progress-preset" data-progress-preset="25,50,75">
                                ${escapeHtml(l('Notification:ProgressPresetQuarters'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-progress-preset" data-progress-preset="20,40,60,80">
                                ${escapeHtml(l('Notification:ProgressPresetFifths'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-progress-preset" data-progress-preset="10,20,30,40,50,60,70,80,90">
                                ${escapeHtml(l('Notification:ProgressPresetTenths'))}
                            </button>
                            <button type="button" class="bbl-var-chip bbl-progress-clear-btn text-danger">
                                ${escapeHtml(l('Notification:ProgressThresholdsBtnClear'))}
                            </button>
                        </div>
                    </div>
                    <div class="bbl-notify-progress-tags mt-2">
                        ${renderProgressThresholdTagsHtml(thresholds)}
                    </div>
                    <div class="d-flex align-items-center gap-2 mt-2">
                        <input type="text"
                               inputmode="numeric"
                               class="form-control form-control-sm bbl-tabular bbl-notify-progress-input"
                               maxlength="256"
                               placeholder="${escapeHtml(l('Notification:ProgressThresholdsInputPlaceholder'))}"
                               value="${escapeHtml(pendingInput)}" />
                        <button type="button" class="btn btn-sm btn-outline-secondary flex-shrink-0 bbl-btn-add-progress">
                            ${escapeHtml(l('Notification:ProgressThresholdsBtnAdd'))}
                        </button>
                    </div>
                    <div class="small text-muted mt-1">
                        ${escapeHtml(l('Notification:ProgressThresholdsHint'))}
                    </div>
                </div>`;
            }

            return `<div class="bbl-notify-rule-box mt-3"
                         data-state="${st.state}"
                         data-provider="${escapeHtml(p.name)}">
                <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
                    <div class="d-flex flex-wrap align-items-center gap-2">
                        <span class="bbl-pill bbl-pill-online">${escapeHtml(p.displayName)}</span>
                        ${p.description ? `<span class="small text-muted">${escapeHtml(p.description)}</span>` : ''}
                    </div>
                    <button type="button"
                            class="btn btn-sm btn-outline-secondary bbl-btn-test-notify"
                            data-state="${st.state}"
                            data-provider="${escapeHtml(p.name)}"
                            data-provider-label="${escapeHtml(p.displayName)}">
                        ${escapeHtml(l('Notification:BtnTestSend'))}
                    </button>
                </div>
                ${progressThresholdsHtml}
                ${activeTimeHtml}
                ${paramsHtml}
                ${contentEditorHtml}
            </div>`;
        }

        function renderStates() {
            const container = document.getElementById('NotifyStatesContainer');
            const navEl = document.getElementById('NotifyStateTabsNav');
            if (!currentSettings) {
                if (navEl) {
                    navEl.innerHTML = '';
                }
                container.innerHTML = '';
                return;
            }

            const providers = currentSettings.availableProviders || [];
            const states = currentSettings.availableStates || [];
            if (states.length === 0) {
                if (navEl) {
                    navEl.innerHTML = '';
                }
                container.innerHTML = '';
                return;
            }

            if (selectedState === null || !states.some(s => s.state === selectedState)) {
                selectedState = states[0].state;
            }

            renderTabsNav(states, providers);

            const st = states.find(s => s.state === selectedState) || states[0];

            const togglesHtml = providers.map(p => {
                const key = ruleKey(st.state, p.name);
                const rule = draftRules.get(key);
                const checked = rule && rule.isEnabled ? 'checked' : '';
                const inputId = `NotifyToggle_${st.state}_${sanitizeIdToken(p.name)}`;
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
                if (!rule || !rule.isEnabled) {
                    return '';
                }
                return renderProviderRuleBox(st, p, rule);
            }).join('');

            container.innerHTML = `<div class="bbl-notify-state-card"
                                        id="NotifyStatePane_${st.state}"
                                        role="tabpanel"
                                        aria-labelledby="NotifyStateTab_${st.state}">
                <div>
                    <div class="fs-6 fw-semibold">${escapeHtml(st.displayName)}</div>
                    <div class="small text-muted mt-1">
                        <span>${escapeHtml(l('Notification:StateDefaultTemplateLabel'))}</span>
                        <span class="bbl-tabular">${escapeHtml(st.defaultTemplate)}</span>
                    </div>
                </div>

                <div class="bbl-notify-channels-bar">
                    <span class="small fw-semibold text-muted">${escapeHtml(l('Notification:StateChannelsLabel'))}</span>
                    <div class="d-flex flex-wrap gap-3 align-items-center">${togglesHtml}</div>
                </div>

                ${activeBoxesHtml || `<div class="bbl-empty-state py-4 px-3 mt-3 small text-muted">${escapeHtml(l('Notification:UncheckedHint'))}</div>`}
            </div>`;
        }

        function resolveEntryCronForSave(entry) {
            const mode = entry.timeMode || 'allday';
            if (mode === 'allday') {
                return { ok: true, cron: null, timeZoneId: null };
            }

            const tz = (entry.timeZoneId && entry.timeZoneId.trim()) ? entry.timeZoneId.trim() : getDefaultTimeZoneId();
            if (mode === 'custom') {
                const compiled = buildDailyWindowCron(entry.activeStartTime, entry.activeEndTime);
                if (!compiled) {
                    return { ok: false, reason: 'range' };
                }
                return { ok: true, cron: compiled, timeZoneId: tz };
            }

            const parsed = parseScheduleCron(entry.cronExpression);
            if (!parsed) {
                return { ok: false, reason: 'cron' };
            }
            return { ok: true, cron: parsed.normalized, timeZoneId: tz };
        }

        function validateAllDraftRules() {
            if (!currentSettings) {
                return true;
            }

            const states = currentSettings.availableStates || [];
            const providers = currentSettings.availableProviders || [];

            for (const st of states) {
                for (const p of providers) {
                    const entry = draftRules.get(ruleKey(st.state, p.name));
                    if (!entry || !entry.isEnabled) {
                        continue;
                    }

                    if (isPrintProgressState(st)) {
                        const rawPending = (entry.pendingProgressInput || '').trim();
                        if (rawPending) {
                            const parsedPending = parseProgressThresholdsInput(rawPending);
                            if (!parsedPending.ok) {
                                if (selectedState !== st.state) {
                                    selectedState = st.state;
                                    renderStates();
                                }
                                const box = modalEl.querySelector(`.bbl-notify-rule-box[data-provider="${CSS.escape(p.name)}"]`);
                                const progressInput = box ? box.querySelector('.bbl-notify-progress-input') : null;
                                if (progressInput) {
                                    progressInput.focus();
                                }
                                abp.notify.warn(`${st.displayName} · ${p.displayName}: ${l('Notification:InvalidProgressThreshold', parsedPending.invalidToken)}`);
                                return false;
                            }
                            entry.progressThresholds = normalizeProgressThresholds((entry.progressThresholds || []).concat(parsedPending.values));
                            entry.pendingProgressInput = '';
                            if (selectedState === st.state) {
                                const box = modalEl.querySelector(`.bbl-notify-rule-box[data-provider="${CSS.escape(p.name)}"]`);
                                const progressInput = box ? box.querySelector('.bbl-notify-progress-input') : null;
                                if (progressInput) {
                                    progressInput.value = '';
                                }
                                refreshBoxProgressTagsDom(box, entry);
                            }
                        }

                        entry.progressThresholds = normalizeProgressThresholds(entry.progressThresholds || []);
                        if (entry.progressThresholds.length === 0) {
                            if (selectedState !== st.state) {
                                selectedState = st.state;
                                renderStates();
                            }
                            const box = modalEl.querySelector(`.bbl-notify-rule-box[data-provider="${CSS.escape(p.name)}"]`);
                            const progressInput = box ? box.querySelector('.bbl-notify-progress-input') : null;
                            if (progressInput) {
                                progressInput.focus();
                            }
                            abp.notify.warn(`${st.displayName} · ${p.displayName}: ${l('Notification:ProgressThresholdsRequired')}`);
                            return false;
                        }
                    }

                    const cronCheck = resolveEntryCronForSave(entry);
                    if (!cronCheck.ok) {
                        if (selectedState !== st.state) {
                            selectedState = st.state;
                            renderStates();
                        }
                        const box = modalEl.querySelector(`.bbl-notify-rule-box[data-provider="${CSS.escape(p.name)}"]`);
                        if (cronCheck.reason === 'range') {
                            const timeInput = box ? box.querySelector('.bbl-notify-time-start') : null;
                            if (timeInput) {
                                timeInput.focus();
                            }
                            abp.notify.warn(`${st.displayName} · ${p.displayName}: ${l('Notification:InvalidActiveTimeRange')}`);
                        } else {
                            const cronInput = box ? box.querySelector('.bbl-notify-cron-input') : null;
                            if (cronInput) {
                                cronInput.focus();
                            }
                            abp.notify.warn(`${st.displayName} · ${p.displayName}: ${l('Notification:InvalidScheduleCron', entry.cronExpression || '')}`);
                        }
                        return false;
                    }

                    const paramsMeta = Array.isArray(p.parameters) ? p.parameters : [];
                    for (const param of paramsMeta) {
                        if (!param.isRequired) {
                            continue;
                        }
                        const rawVal = (entry.parameters && entry.parameters[param.key]) || '';
                        if (String(rawVal).trim().length === 0) {
                            if (selectedState !== st.state) {
                                selectedState = st.state;
                                renderStates();
                            }
                            const box = modalEl.querySelector(`.bbl-notify-rule-box[data-provider="${CSS.escape(p.name)}"]`);
                            const paramEl = box
                                ? box.querySelector(`.bbl-notify-param-input[data-param-key="${CSS.escape(param.key)}"], .bbl-notify-param-multiselect[data-param-key="${CSS.escape(param.key)}"] input`)
                                : null;
                            if (paramEl) {
                                paramEl.focus();
                            }
                            abp.notify.warn(`${st.displayName} · ${p.displayName} - ${param.displayName}: ${l('Notification:RequiredParamMissing')}`);
                            return false;
                        }
                    }
                }
            }

            return true;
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

            const defaultTz = getDefaultTimeZoneId();
            draftRules = new Map();
            (settings.rules || []).forEach(r => {
                const rawCron = (r.activeScheduleCron || '').trim();
                let timeMode = 'allday';
                let startVal = DEFAULT_START_TIME;
                let endVal = DEFAULT_END_TIME;
                let cronExpr = DEFAULT_CRON;

                if (rawCron) {
                    const extracted = tryExtractDailyWindowFromCron(rawCron);
                    if (extracted) {
                        timeMode = 'custom';
                        startVal = extracted.start;
                        endVal = extracted.end;
                        cronExpr = rawCron;
                    } else {
                        timeMode = 'cron';
                        cronExpr = rawCron;
                    }
                }

                draftRules.set(ruleKey(r.triggerState, r.providerName), {
                    triggerState: r.triggerState,
                    providerName: r.providerName,
                    isEnabled: r.isEnabled,
                    timeMode: timeMode,
                    activeStartTime: startVal,
                    activeEndTime: endVal,
                    cronExpression: cronExpr,
                    timeZoneId: r.timeZoneId || defaultTz,
                    progressThresholds: normalizeProgressThresholds(r.progressThresholds || []),
                    pendingProgressInput: '',
                    customTemplate: r.customTemplate || '',
                    parameters: Object.assign({}, r.parameters || {})
                });
            });

            const states = settings.availableStates || [];
            const providers = settings.availableProviders || [];
            const firstConfiguredState = states.find(st => countEnabledProvidersForState(st.state, providers) > 0);
            selectedState = firstConfiguredState
                ? firstConfiguredState.state
                : (states.length > 0 ? states[0].state : null);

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

        modalEl.addEventListener('keydown', e => {
            if (e.target && e.target.classList.contains('bbl-notify-progress-input') && e.key === 'Enter') {
                e.preventDefault();
                commitProgressInputFromBox(e.target.closest('.bbl-notify-rule-box'), true);
                return;
            }

            const tabBtn = e.target ? e.target.closest('.bbl-notify-tab-btn') : null;
            if (!tabBtn) {
                return;
            }
            if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp' && e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') {
                return;
            }

            const tabs = Array.from(modalEl.querySelectorAll('.bbl-notify-tab-btn'));
            const idx = tabs.indexOf(tabBtn);
            if (idx < 0 || tabs.length <= 1) {
                return;
            }

            e.preventDefault();
            const delta = (e.key === 'ArrowDown' || e.key === 'ArrowRight') ? 1 : -1;
            const nextIdx = (idx + delta + tabs.length) % tabs.length;
            const nextTab = tabs[nextIdx];
            const nextState = parseStateValue(nextTab.dataset.state);

            syncDraftFromDom();
            activeTemplateTextarea = null;
            selectedState = nextState;
            renderStates();

            const refreshedBtn = document.getElementById(`NotifyStateTab_${nextState}`);
            if (refreshedBtn) {
                refreshedBtn.focus();
            }
        });

        modalEl.addEventListener('input', e => {
            if (!e.target) {
                return;
            }
            if (e.target.classList.contains('bbl-notify-time-start') || e.target.classList.contains('bbl-notify-time-end')) {
                const box = e.target.closest('.bbl-notify-rule-box');
                if (!box) {
                    return;
                }
                const startEl = box.querySelector('.bbl-notify-time-start');
                const endEl = box.querySelector('.bbl-notify-time-end');
                const badgeEl = box.querySelector('.bbl-notify-overnight-badge');
                const previewCodeEl = box.querySelector('.bbl-notify-cron-preview-code');
                if (startEl && endEl) {
                    if (badgeEl) {
                        badgeEl.classList.toggle('d-none', !isOvernightRange(startEl.value, endEl.value));
                    }
                    if (previewCodeEl) {
                        previewCodeEl.textContent = buildDailyWindowCron(startEl.value, endEl.value) || '--';
                    }
                }
            }
        });

        modalEl.addEventListener('change', e => {
            if (!e.target) {
                return;
            }

            if (e.target.classList.contains('bbl-notify-provider-toggle')) {
                syncDraftFromDom();
                const state = parseStateValue(e.target.dataset.state);
                const providerName = e.target.dataset.provider;
                const key = ruleKey(state, providerName);
                const existing = draftRules.get(key) || {
                    triggerState: state,
                    providerName: providerName,
                    isEnabled: false,
                    timeMode: 'allday',
                    activeStartTime: DEFAULT_START_TIME,
                    activeEndTime: DEFAULT_END_TIME,
                    cronExpression: DEFAULT_CRON,
                    timeZoneId: getDefaultTimeZoneId(),
                    progressThresholds: isPrintProgressState(state) ? DEFAULT_PROGRESS_THRESHOLDS.slice() : [],
                    pendingProgressInput: '',
                    customTemplate: '',
                    parameters: {}
                };
                if (e.target.checked && isPrintProgressState(state) && (!existing.progressThresholds || existing.progressThresholds.length === 0)) {
                    existing.progressThresholds = DEFAULT_PROGRESS_THRESHOLDS.slice();
                }
                existing.isEnabled = e.target.checked;
                draftRules.set(key, existing);
                renderStates();
                return;
            }

            if (e.target.classList.contains('bbl-notify-time-mode')) {
                const box = e.target.closest('.bbl-notify-rule-box');
                if (!box) {
                    return;
                }
                const state = parseStateValue(box.dataset.state);
                const providerName = box.dataset.provider;
                const prevEntry = draftRules.get(ruleKey(state, providerName));
                const prevMode = prevEntry ? prevEntry.timeMode : 'allday';
                const nextMode = e.target.value;

                const tzGroup = box.querySelector('.bbl-notify-tz-group');
                const timeControls = box.querySelector('.bbl-notify-time-controls');
                const cronControls = box.querySelector('.bbl-notify-cron-controls');
                const startEl = box.querySelector('.bbl-notify-time-start');
                const endEl = box.querySelector('.bbl-notify-time-end');
                const cronEl = box.querySelector('.bbl-notify-cron-input');
                const badgeEl = box.querySelector('.bbl-notify-overnight-badge');
                const previewCodeEl = box.querySelector('.bbl-notify-cron-preview-code');

                if (prevMode === 'custom' && nextMode === 'cron' && startEl && endEl && cronEl) {
                    const compiled = buildDailyWindowCron(startEl.value, endEl.value);
                    if (compiled) {
                        cronEl.value = compiled;
                    }
                } else if (prevMode === 'cron' && nextMode === 'custom' && startEl && endEl && cronEl) {
                    const extracted = tryExtractDailyWindowFromCron(cronEl.value);
                    if (extracted) {
                        startEl.value = extracted.start;
                        endEl.value = extracted.end;
                    }
                }

                if (tzGroup) {
                    tzGroup.classList.toggle('d-none', nextMode === 'allday');
                }
                if (timeControls) {
                    timeControls.classList.toggle('d-none', nextMode !== 'custom');
                }
                if (cronControls) {
                    cronControls.classList.toggle('d-none', nextMode !== 'cron');
                }
                if (nextMode === 'custom' && startEl && endEl) {
                    if (!startEl.value) {
                        startEl.value = DEFAULT_START_TIME;
                    }
                    if (!endEl.value) {
                        endEl.value = DEFAULT_END_TIME;
                    }
                    if (badgeEl) {
                        badgeEl.classList.toggle('d-none', !isOvernightRange(startEl.value, endEl.value));
                    }
                    if (previewCodeEl) {
                        previewCodeEl.textContent = buildDailyWindowCron(startEl.value, endEl.value) || '--';
                    }
                }
                if (nextMode === 'cron' && cronEl && !cronEl.value.trim()) {
                    cronEl.value = DEFAULT_CRON;
                }

                syncDraftFromDom();
            }
        });

        modalEl.addEventListener('click', async e => {
            const tabBtn = e.target.closest('.bbl-notify-tab-btn');
            if (tabBtn) {
                const nextState = parseStateValue(tabBtn.dataset.state);
                if (nextState !== selectedState) {
                    syncDraftFromDom();
                    activeTemplateTextarea = null;
                    selectedState = nextState;
                    renderStates();
                }
                return;
            }

            const addProgressBtn = e.target.closest('.bbl-btn-add-progress');
            if (addProgressBtn) {
                commitProgressInputFromBox(addProgressBtn.closest('.bbl-notify-rule-box'), true);
                return;
            }

            const removeProgressBtn = e.target.closest('.bbl-notify-progress-tag-remove');
            if (removeProgressBtn) {
                const box = removeProgressBtn.closest('.bbl-notify-rule-box');
                if (box) {
                    syncDraftFromDom();
                    const state = parseStateValue(box.dataset.state);
                    const provider = box.dataset.provider;
                    const entry = draftRules.get(ruleKey(state, provider));
                    const targetPct = Number(removeProgressBtn.dataset.removeProgress);
                    if (entry) {
                        entry.progressThresholds = normalizeProgressThresholds(
                            (entry.progressThresholds || []).filter(v => v !== targetPct)
                        );
                        refreshBoxProgressTagsDom(box, entry);
                    }
                }
                return;
            }

            const progressPresetBtn = e.target.closest('.bbl-progress-preset');
            if (progressPresetBtn) {
                const box = progressPresetBtn.closest('.bbl-notify-rule-box');
                if (box) {
                    syncDraftFromDom();
                    const state = parseStateValue(box.dataset.state);
                    const provider = box.dataset.provider;
                    const entry = draftRules.get(ruleKey(state, provider));
                    const parsed = parseProgressThresholdsInput(progressPresetBtn.dataset.progressPreset || '');
                    if (entry && parsed.ok) {
                        entry.progressThresholds = parsed.values;
                        entry.pendingProgressInput = '';
                        const inputEl = box.querySelector('.bbl-notify-progress-input');
                        if (inputEl) {
                            inputEl.value = '';
                        }
                        refreshBoxProgressTagsDom(box, entry);
                    }
                }
                return;
            }

            const clearProgressBtn = e.target.closest('.bbl-progress-clear-btn');
            if (clearProgressBtn) {
                const box = clearProgressBtn.closest('.bbl-notify-rule-box');
                if (box) {
                    syncDraftFromDom();
                    const state = parseStateValue(box.dataset.state);
                    const provider = box.dataset.provider;
                    const entry = draftRules.get(ruleKey(state, provider));
                    if (entry) {
                        entry.progressThresholds = [];
                        entry.pendingProgressInput = '';
                        const inputEl = box.querySelector('.bbl-notify-progress-input');
                        if (inputEl) {
                            inputEl.value = '';
                            inputEl.focus();
                        }
                        refreshBoxProgressTagsDom(box, entry);
                    }
                }
                return;
            }

            const presetBtn = e.target.closest('.bbl-cron-preset');
            if (presetBtn) {
                const box = presetBtn.closest('.bbl-notify-rule-box');
                const cronInput = box ? box.querySelector('.bbl-notify-cron-input') : null;
                if (cronInput && presetBtn.dataset.cron) {
                    cronInput.value = presetBtn.dataset.cron;
                    cronInput.focus();
                    syncDraftFromDom();
                }
                return;
            }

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
                const box = testBtn.closest('.bbl-notify-rule-box');
                if (!commitProgressInputFromBox(box, true)) {
                    return;
                }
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
                            progressThresholds: isPrintProgressState(state) && entry
                                ? normalizeProgressThresholds(entry.progressThresholds || [])
                                : null,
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

            if (!validateAllDraftRules()) {
                return;
            }

            const deviceId = document.getElementById('NotifyDeviceId').value;
            const stamp = document.getElementById('NotifyDeviceConcurrencyStamp').value;
            const autoBannerVisible = !document.getElementById('NotifyAutoConnectBanner').classList.contains('d-none');
            const enableAutoConnect = autoBannerVisible && document.getElementById('CheckNotifyEnableAutoConnect').checked;

            const rulesPayload = [];
            draftRules.forEach(rule => {
                if (rule.isEnabled) {
                    const resolved = resolveEntryCronForSave(rule);
                    rulesPayload.push({
                        triggerState: rule.triggerState,
                        providerName: rule.providerName,
                        isEnabled: true,
                        activeScheduleCron: resolved.cron,
                        timeZoneId: resolved.timeZoneId,
                        progressThresholds: isPrintProgressState(rule.triggerState)
                            ? normalizeProgressThresholds(rule.progressThresholds || [])
                            : null,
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
