(() => {
    'use strict';

    const i18nEl = document.getElementById('gsx-setup-i18n');
    const i18n = i18nEl ? JSON.parse(i18nEl.textContent || '{}') : {};
    const csrfMeta = document.querySelector('meta[name="csrf-token"]');
    const cultureMeta = document.querySelector('meta[name="setup-culture"]');
    const currentCulture = cultureMeta ? cultureMeta.content : '';

    const els = {
        appTitle: document.getElementById('gsx-app-title'),
        safeModeBanner: document.getElementById('gsx-safe-mode-banner'),
        globalAlert: document.getElementById('gsx-global-alert'),
        stepList: document.getElementById('gsx-step-list'),
        stepHeader: document.getElementById('gsx-step-header'),
        stepForm: document.getElementById('gsx-step-form'),
        stepFeedback: document.getElementById('gsx-step-feedback'),
        btnPrev: document.getElementById('gsx-btn-prev'),
        btnTest: document.getElementById('gsx-btn-test'),
        btnSubmit: document.getElementById('gsx-btn-submit'),
        overlay: document.getElementById('gsx-overlay'),
        overlayTitle: document.getElementById('gsx-overlay-title'),
        overlayMessage: document.getElementById('gsx-overlay-message')
    };

    const state = {
        concurrencyStamp: '',
        steps: [],
        activeIndex: 0,
        draftValuesByStep: {},
        busy: false
    };

    function buildApiUrl(subPath) {
        const base = `/api/setup/wizard/${subPath}`;
        if (!currentCulture) {
            return base;
        }
        return `${base}?culture=${encodeURIComponent(currentCulture)}`;
    }

    async function apiRequest(method, subPath, body) {
        const headers = {
            'Accept': 'application/json'
        };
        if (csrfMeta && csrfMeta.content) {
            headers['RequestVerificationToken'] = csrfMeta.content;
        }
        if (body !== undefined) {
            headers['Content-Type'] = 'application/json';
        }

        const resp = await fetch(buildApiUrl(subPath), {
            method,
            headers,
            body: body !== undefined ? JSON.stringify(body) : undefined,
            credentials: 'same-origin'
        });

        let json = null;
        const text = await resp.text();
        if (text) {
            try {
                json = JSON.parse(text);
            } catch {
                json = null;
            }
        }

        if (!resp.ok) {
            const msg = (json && json.error && json.error.message) || `HTTP ${resp.status}`;
            const err = new Error(msg);
            err.status = resp.status;
            err.payload = json;
            throw err;
        }

        return json;
    }

    function setBusy(isBusy) {
        state.busy = isBusy;
        els.btnPrev.disabled = isBusy;
        els.btnTest.disabled = isBusy;
        els.btnSubmit.disabled = isBusy;
    }

    function showAlert(el, kind, message) {
        if (!message) {
            el.hidden = true;
            el.textContent = '';
            return;
        }
        el.className = `gsx-alert gsx-alert-${kind}`;
        el.textContent = message;
        el.hidden = false;
    }

    function clearFieldErrors() {
        els.stepForm.querySelectorAll('.gsx-field-error').forEach(node => {
            node.textContent = '';
            node.hidden = true;
        });
        els.stepForm.querySelectorAll('.is-invalid').forEach(node => {
            node.classList.remove('is-invalid');
        });
    }

    function applyIssues(issues) {
        clearFieldErrors();
        if (!Array.isArray(issues)) {
            return;
        }
        for (const issue of issues) {
            if (!issue.fieldKey) {
                continue;
            }
            const fieldWrap = els.stepForm.querySelector(`[data-field-key="${CSS.escape(issue.fieldKey)}"]`);
            if (!fieldWrap) {
                continue;
            }
            const errEl = fieldWrap.querySelector('.gsx-field-error');
            const inputEl = fieldWrap.querySelector('.gsx-input, .gsx-select, .gsx-textarea');
            if (errEl) {
                errEl.textContent = issue.message;
                errEl.hidden = false;
            }
            if (inputEl) {
                inputEl.classList.add('is-invalid');
            }
        }
    }

    function collectActiveFormValues() {
        const step = state.steps[state.activeIndex];
        if (!step) {
            return {};
        }
        const values = {};
        for (const field of step.fields) {
            const wrap = els.stepForm.querySelector(`[data-field-key="${CSS.escape(field.key)}"]`);
            if (!wrap) {
                continue;
            }

            if (field.inputType === 'Boolean') {
                const checkbox = wrap.querySelector('input[type="checkbox"]');
                values[field.key] = checkbox && checkbox.checked ? 'true' : 'false';
            } else if (field.inputType === 'MultiSelect') {
                const checked = Array.from(wrap.querySelectorAll('input[type="checkbox"]:checked'))
                    .map(cb => cb.value);
                values[field.key] = checked.join(',');
            } else {
                const control = wrap.querySelector('input, select, textarea');
                values[field.key] = control ? control.value : '';
            }
        }

        state.draftValuesByStep[step.stepId] = { ...values };
        return values;
    }

    function updateFieldVisibility() {
        const step = state.steps[state.activeIndex];
        if (!step) {
            return;
        }
        const currentValues = collectActiveFormValues();
        for (const field of step.fields) {
            if (!field.visibility || !field.visibility.dependsOnFieldKey) {
                continue;
            }
            const wrap = els.stepForm.querySelector(`[data-field-key="${CSS.escape(field.key)}"]`);
            if (!wrap) {
                continue;
            }
            const depKey = Object.keys(currentValues).find(
                k => k.toLowerCase() === field.visibility.dependsOnFieldKey.toLowerCase()
            );
            const depVal = depKey ? (currentValues[depKey] || '') : '';
            const allowed = Array.isArray(field.visibility.allowedValues) &&
                field.visibility.allowedValues.some(v => v.toLowerCase() === depVal.toLowerCase());
            wrap.hidden = !allowed;
        }
    }

    function renderSidebar() {
        els.stepList.innerHTML = '';
        state.steps.forEach((step, idx) => {
            const li = document.createElement('li');
            li.className = 'gsx-step-item' +
                (idx === state.activeIndex ? ' active' : '') +
                (step.isCompleted ? ' completed' : '');

            const badge = document.createElement('div');
            badge.className = 'gsx-step-badge';
            badge.textContent = step.isCompleted ? '✓' : String(idx + 1);

            const meta = document.createElement('div');
            meta.className = 'gsx-step-meta';

            const title = document.createElement('span');
            title.className = 'gsx-step-title';
            title.textContent = step.title;

            const status = document.createElement('span');
            status.className = 'gsx-step-status';
            status.textContent = step.isCompleted
                ? i18n.stepCompleted
                : (step.isRequired ? i18n.stepPending : i18n.optional);

            meta.appendChild(title);
            meta.appendChild(status);
            li.appendChild(badge);
            li.appendChild(meta);

            li.addEventListener('click', () => {
                if (!state.busy && idx !== state.activeIndex) {
                    collectActiveFormValues();
                    state.activeIndex = idx;
                    renderActiveStep();
                }
            });

            els.stepList.appendChild(li);
        });
    }

    function createFieldControl(step, field, initialVal) {
        if (field.inputType === 'Select') {
            const select = document.createElement('select');
            select.className = 'gsx-select';
            select.name = field.key;
            for (const opt of (field.options || [])) {
                const optionEl = document.createElement('option');
                optionEl.value = opt.value;
                optionEl.textContent = opt.description ? `${opt.label} — ${opt.description}` : opt.label;
                if (initialVal && opt.value.toLowerCase() === initialVal.toLowerCase()) {
                    optionEl.selected = true;
                }
                select.appendChild(optionEl);
            }
            select.addEventListener('change', updateFieldVisibility);
            return select;
        }

        if (field.inputType === 'MultiSelect') {
            const selectedSet = new Set(
                (initialVal || '')
                    .split(',')
                    .map(x => x.trim().toLowerCase())
                    .filter(Boolean)
            );
            const grid = document.createElement('div');
            grid.className = 'gsx-multiselect-grid';
            for (const opt of (field.options || [])) {
                const label = document.createElement('label');
                label.className = 'gsx-multiselect-option';
                const cb = document.createElement('input');
                cb.type = 'checkbox';
                cb.value = opt.value;
                cb.checked = selectedSet.has(opt.value.toLowerCase());
                cb.addEventListener('change', updateFieldVisibility);
                const text = document.createElement('span');
                text.textContent = opt.label;
                label.appendChild(cb);
                label.appendChild(text);
                grid.appendChild(label);
            }
            return grid;
        }

        if (field.inputType === 'Boolean') {
            const row = document.createElement('label');
            row.className = 'gsx-checkbox-row';
            const cb = document.createElement('input');
            cb.type = 'checkbox';
            cb.checked = initialVal === 'true' || initialVal === '1';
            cb.addEventListener('change', updateFieldVisibility);
            const desc = document.createElement('span');
            desc.textContent = field.placeholder || field.displayName;
            row.appendChild(cb);
            row.appendChild(desc);
            return row;
        }

        if (field.inputType === 'Textarea') {
            const ta = document.createElement('textarea');
            ta.className = 'gsx-textarea';
            ta.rows = 4;
            ta.name = field.key;
            ta.value = initialVal || '';
            if (field.placeholder) {
                ta.placeholder = field.placeholder;
            }
            ta.addEventListener('input', updateFieldVisibility);
            return ta;
        }

        if (field.inputType === 'Password' || field.isSecret) {
            const wrap = document.createElement('div');
            wrap.className = 'gsx-password-wrap';
            const input = document.createElement('input');
            input.type = 'password';
            input.className = 'gsx-input';
            input.name = field.key;
            input.autocomplete = 'new-password';
            input.value = initialVal || '';
            input.placeholder = field.hasExistingValue
                ? i18n.secretConfiguredHint
                : (field.placeholder || '');
            input.addEventListener('input', updateFieldVisibility);

            const toggle = document.createElement('button');
            toggle.type = 'button';
            toggle.className = 'gsx-password-toggle';
            toggle.textContent = 'Show';
            toggle.addEventListener('click', () => {
                const isPwd = input.type === 'password';
                input.type = isPwd ? 'text' : 'password';
                toggle.textContent = isPwd ? 'Hide' : 'Show';
            });

            wrap.appendChild(input);
            wrap.appendChild(toggle);
            return wrap;
        }

        const input = document.createElement('input');
        input.type = field.inputType === 'Number' ? 'number' : 'text';
        input.className = 'gsx-input';
        input.name = field.key;
        input.value = initialVal || '';
        if (field.placeholder) {
            input.placeholder = field.placeholder;
        }
        input.addEventListener('input', updateFieldVisibility);
        return input;
    }

    function renderActiveStep() {
        renderSidebar();
        showAlert(els.stepFeedback, 'success', '');

        const step = state.steps[state.activeIndex];
        els.stepHeader.innerHTML = '';
        els.stepForm.innerHTML = '';

        if (!step) {
            return;
        }

        const h2 = document.createElement('h2');
        h2.textContent = step.title;
        els.stepHeader.appendChild(h2);

        if (step.description) {
            const p = document.createElement('p');
            p.textContent = step.description;
            els.stepHeader.appendChild(p);
        }

        const draft = state.draftValuesByStep[step.stepId] || {};

        for (const field of step.fields) {
            const fieldDiv = document.createElement('div');
            fieldDiv.className = 'gsx-field';
            fieldDiv.dataset.fieldKey = field.key;

            const label = document.createElement('label');
            label.className = 'gsx-field-label';
            label.textContent = field.displayName;
            if (field.isRequired && !(field.isSecret && field.hasExistingValue)) {
                const star = document.createElement('span');
                star.className = 'gsx-required-mark';
                star.textContent = '*';
                label.appendChild(star);
            }
            fieldDiv.appendChild(label);

            const initialVal = draft[field.key] !== undefined
                ? draft[field.key]
                : (field.isSecret ? '' : (field.currentValue ?? field.defaultValue ?? ''));

            fieldDiv.appendChild(createFieldControl(step, field, initialVal));

            if (field.description) {
                const desc = document.createElement('div');
                desc.className = 'gsx-field-desc';
                desc.textContent = field.description;
                fieldDiv.appendChild(desc);
            }

            const err = document.createElement('div');
            err.className = 'gsx-field-error';
            err.hidden = true;
            fieldDiv.appendChild(err);

            els.stepForm.appendChild(fieldDiv);
        }

        els.btnPrev.hidden = state.activeIndex === 0;
        const isLastStep = state.activeIndex === state.steps.length - 1;
        els.btnSubmit.textContent = isLastStep ? i18n.buttonComplete : i18n.buttonSaveAndNext;

        updateFieldVisibility();
    }

    async function waitForHostReload() {
        els.overlayTitle.textContent = i18n.reloadingTitle;
        els.overlayMessage.textContent = i18n.reloadingMessage;
        els.overlay.hidden = false;

        await new Promise(r => setTimeout(r, 900));

        const deadline = Date.now() + 45000;
        while (Date.now() < deadline) {
            try {
                const status = await apiRequest('GET', 'status');
                if (status && !status.pendingHostReload) {
                    els.overlay.hidden = true;
                    return status;
                }
            } catch {
                // Host is rebuilding container; retry shortly.
            }
            await new Promise(r => setTimeout(r, 600));
        }

        els.overlay.hidden = true;
        throw new Error('Timed out waiting for host reload.');
    }

    async function loadSchema(preferredStepId) {
        const snapshot = await apiRequest('GET', 'schema');
        state.concurrencyStamp = snapshot.status.concurrencyStamp;
        state.steps = snapshot.steps || [];

        if (snapshot.status.applicationName) {
            els.appTitle.textContent = `${snapshot.status.applicationName} — ${i18n.title}`;
        }

        if (snapshot.status.isDegradedSafeMode && snapshot.status.safeModeReason) {
            const msg = (i18n.safeModeTemplate || '{0}').replace('{0}', snapshot.status.safeModeReason);
            showAlert(els.safeModeBanner, 'warning', msg);
        } else {
            showAlert(els.safeModeBanner, 'warning', '');
        }

        if (preferredStepId) {
            const idx = state.steps.findIndex(s => s.stepId === preferredStepId);
            if (idx >= 0) {
                state.activeIndex = idx;
            }
        } else {
            const firstIncomplete = state.steps.findIndex(s => !s.isCompleted);
            state.activeIndex = firstIncomplete >= 0 ? firstIncomplete : 0;
        }

        renderActiveStep();
    }

    els.btnPrev.addEventListener('click', () => {
        if (state.activeIndex > 0 && !state.busy) {
            collectActiveFormValues();
            state.activeIndex -= 1;
            renderActiveStep();
        }
    });

    els.btnTest.addEventListener('click', async () => {
        const step = state.steps[state.activeIndex];
        if (!step || state.busy) {
            return;
        }
        setBusy(true);
        clearFieldErrors();
        showAlert(els.stepFeedback, 'success', '');

        try {
            const values = collectActiveFormValues();
            const res = await apiRequest('POST', 'validate-step', {
                stepId: step.stepId,
                values
            });
            if (res.succeeded) {
                showAlert(els.stepFeedback, 'success', res.summaryMessage || i18n.validationPassed);
            } else {
                applyIssues(res.issues);
                showAlert(els.stepFeedback, 'danger', res.summaryMessage);
            }
        } catch (err) {
            showAlert(els.stepFeedback, 'danger', err.message);
        } finally {
            setBusy(false);
        }
    });

    els.stepForm.addEventListener('submit', async (ev) => {
        ev.preventDefault();
        const step = state.steps[state.activeIndex];
        if (!step || state.busy) {
            return;
        }

        setBusy(true);
        clearFieldErrors();
        showAlert(els.stepFeedback, 'success', '');

        const isLastStep = state.activeIndex === state.steps.length - 1;
        const nextStepId = !isLastStep ? state.steps[state.activeIndex + 1].stepId : null;

        try {
            const values = collectActiveFormValues();
            const res = await apiRequest('POST', 'apply-step', {
                concurrencyStamp: state.concurrencyStamp,
                stepId: step.stepId,
                values,
                completeSetupAfterApply: isLastStep
            });

            if (!res.succeeded) {
                state.concurrencyStamp = res.concurrencyStamp || state.concurrencyStamp;
                applyIssues(res.issues);
                showAlert(els.stepFeedback, 'danger', res.message);
                return;
            }

            state.concurrencyStamp = res.concurrencyStamp;
            step.isCompleted = true;

            if (res.requiresHostReload) {
                const reloadedStatus = await waitForHostReload();
                if (reloadedStatus && reloadedStatus.isInitialized) {
                    onSetupCompleted();
                    return;
                }
                await loadSchema(nextStepId);
                return;
            }

            if (res.isInitialized) {
                onSetupCompleted();
                return;
            }

            if (!isLastStep) {
                state.activeIndex += 1;
                renderActiveStep();
            } else {
                await apiRequest('POST', 'complete', {
                    concurrencyStamp: state.concurrencyStamp
                });
                onSetupCompleted();
            }
        } catch (err) {
            showAlert(els.stepFeedback, 'danger', err.message);
        } finally {
            setBusy(false);
        }
    });

    function onSetupCompleted() {
        els.overlayTitle.textContent = i18n.completedTitle;
        els.overlayMessage.textContent = i18n.completedMessage;
        els.overlay.hidden = false;
        setTimeout(() => {
            window.location.href = '/';
        }, 1200);
    }

    loadSchema().catch(err => {
        showAlert(els.globalAlert, 'danger', err.message);
    });
})();
