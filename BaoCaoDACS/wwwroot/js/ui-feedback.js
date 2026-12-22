(() => {
    // Bắt buộc dùng khi ghép dữ liệu vào chuỗi HTML: tên võ sinh, câu lạc bộ... do người dùng tự nhập.
    window.escapeHtml = value => String(value ?? '').replace(/[&<>"'`=\/]/g, c => `&#${c.charCodeAt(0)};`);

    window.uiNotify = (message, icon = 'info') => {
        if (!window.Swal) return window.alert(message);
        return Swal.fire({
            toast: true,
            position: 'top-end',
            text: message,
            icon,
            showConfirmButton: false,
            timer: 3500,
            timerProgressBar: true
        });
    };

    const approved = new WeakSet();
    async function ask(event, element, proceed) {
        if (approved.has(element)) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        const text = element.dataset.confirm;
        const confirmed = window.Swal
            ? (await Swal.fire({
                text,
                icon: 'warning',
                showCancelButton: true,
                confirmButtonText: 'Xác nhận',
                cancelButtonText: 'Hủy'
            })).isConfirmed
            : window.confirm(text);
        if (!confirmed) return;

        // Replay the original action once so validation and submitter attributes still apply.
        approved.add(element);
        try {
            proceed();
        } finally {
            approved.delete(element);
        }
    }

    document.addEventListener('click', event => {
        const control = event.target.closest('a[data-confirm], button[data-confirm], input[data-confirm]');
        if (control && !(control.form && control.type === 'submit')) {
            ask(event, control, () => control.click());
        }
    }, true);

    document.addEventListener('submit', event => {
        const form = event.target;
        const button = event.submitter;
        const source = button?.matches('[data-confirm]') ? button : form;
        if (source.matches('[data-confirm]')) {
            ask(event, source, () => form.requestSubmit(button));
        }
    }, true);

    const busy = new Map();
    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.method !== 'post') return;

        // Wait for validation handlers and for the browser to collect the submitter value.
        setTimeout(() => {
            if (event.defaultPrevented) return;
            for (const button of form.elements) {
                if (button.type !== 'submit' || button.matches(':disabled')) continue;
                const spinner = document.createElement('span');
                spinner.className = 'spinner-border spinner-border-sm me-2';
                spinner.setAttribute('aria-hidden', 'true');
                if (button.tagName === 'INPUT') button.before(spinner);
                else button.prepend(spinner);
                button.disabled = true;
                busy.set(button, spinner);
            }
        }, 0);
    });

    window.addEventListener('pageshow', () => {
        for (const [button, spinner] of busy) {
            spinner.remove();
            button.disabled = false;
        }
        busy.clear();
    });
})();
