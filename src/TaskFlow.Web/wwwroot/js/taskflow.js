window.TaskFlow = (function () {
    function getCsrfToken() {
        const meta = document.querySelector('meta[name="csrf-token"]');
        if (meta && meta.content) return meta.content;
        const input = document.querySelector('input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function toast(message, type = 'success') {
        const container = document.getElementById('tfToastContainer');
        if (!container || !message) return;

        const iconMap = {
            success: 'bi-check-circle-fill text-success',
            danger: 'bi-exclamation-triangle-fill text-danger',
            error: 'bi-exclamation-triangle-fill text-danger',
            info: 'bi-info-circle-fill text-primary',
            warning: 'bi-exclamation-circle-fill text-warning'
        };

        const toastEl = document.createElement('div');
        toastEl.className = 'toast align-items-center border shadow-sm mb-2';
        toastEl.setAttribute('role', 'alert');
        toastEl.setAttribute('aria-live', 'assertive');
        toastEl.setAttribute('aria-atomic', 'true');
        toastEl.innerHTML = `
            <div class="d-flex align-items-center px-3 py-2">
                <i class="bi ${iconMap[type] || iconMap.info} fs-5 me-2"></i>
                <div class="toast-body px-1 flex-grow-1 small fw-medium"></div>
                <button type="button" class="btn-close ms-2" data-bs-dismiss="toast" aria-label="Close"></button>
            </div>
        `;
        toastEl.querySelector('.toast-body').textContent = message;
        container.appendChild(toastEl);

        if (window.bootstrap && window.bootstrap.Toast) {
            const bsToast = new bootstrap.Toast(toastEl, { delay: 4200 });
            toastEl.addEventListener('hidden.bs.toast', () => toastEl.remove());
            bsToast.show();
        } else {
            setTimeout(() => toastEl.remove(), 4200);
        }
    }

    function initSidebar() {
        const toggleBtn = document.getElementById('tfSidebarToggle');
        const sidebar = document.getElementById('tfSidebar');
        const backdrop = document.getElementById('tfSidebarBackdrop');

        if (!toggleBtn || !sidebar) return;

        const close = () => {
            sidebar.classList.remove('open');
            backdrop?.classList.remove('show');
        };

        toggleBtn.addEventListener('click', () => {
            sidebar.classList.toggle('open');
            backdrop?.classList.toggle('show');
        });

        backdrop?.addEventListener('click', close);
    }

    function initThemeToggle() {
        const toggleBtn = document.getElementById('tfThemeToggle');
        if (!toggleBtn) return;

        const updateIcon = (theme) => {
            const icon = toggleBtn.querySelector('i');
            if (!icon) return;
            icon.className = theme === 'dark' ? 'bi bi-sun' : 'bi bi-moon-stars';
        };

        updateIcon(document.documentElement.getAttribute('data-theme') || 'light');

        toggleBtn.addEventListener('click', async () => {
            const current = document.documentElement.getAttribute('data-theme') || 'light';
            const next = current === 'dark' ? 'light' : 'dark';
            document.documentElement.setAttribute('data-theme', next);
            document.cookie = `TaskFlow.Theme=${next}; path=/; max-age=31536000; SameSite=Lax`;
            updateIcon(next);
            window.dispatchEvent(new CustomEvent('taskflow:theme-changed', { detail: { theme: next } }));

            try {
                await fetch('/api/settings/theme', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': getCsrfToken()
                    },
                    body: JSON.stringify({ theme: next })
                });
            } catch {
                // Cookie already applied
            }
        });
    }

    function initConfirmModal() {
        const modalEl = document.getElementById('tfConfirmModal');
        if (!modalEl) return;

        let activeForm = null;
        const titleEl = modalEl.querySelector('#tfConfirmModalTitle');
        const messageEl = modalEl.querySelector('#tfConfirmModalMessage');
        const confirmBtn = modalEl.querySelector('#tfConfirmModalSubmit');

        document.addEventListener('click', (e) => {
            const trigger = e.target.closest('[data-confirm-trigger]');
            if (!trigger) return;

            e.preventDefault();
            activeForm = trigger.closest('form');
            if (titleEl) titleEl.textContent = trigger.getAttribute('data-confirm-title') || 'Confirm Action';
            if (messageEl) messageEl.textContent = trigger.getAttribute('data-confirm-message') || 'Are you sure you want to proceed? This action cannot be undone.';
            if (confirmBtn) confirmBtn.textContent = trigger.getAttribute('data-confirm-btn') || 'Confirm';

            if (window.bootstrap && window.bootstrap.Modal) {
                bootstrap.Modal.getOrCreateInstance(modalEl).show();
            }
        });

        confirmBtn?.addEventListener('click', () => {
            if (activeForm) {
                confirmBtn.disabled = true;
                confirmBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Processing...';
                activeForm.submit();
            }
        });

        modalEl.addEventListener('hidden.bs.modal', () => {
            if (confirmBtn) {
                confirmBtn.disabled = false;
            }
            activeForm = null;
        });
    }

    function initLoadingForms() {
        document.querySelectorAll('form[data-loading-form]').forEach(form => {
            form.addEventListener('submit', () => {
                if (typeof form.checkValidity === 'function' && !form.checkValidity()) return;
                const btn = form.querySelector('button[type="submit"]');
                if (!btn || btn.disabled) return;
                const label = btn.getAttribute('data-loading-text') || 'Saving...';
                btn.disabled = true;
                btn.innerHTML = `<span class="spinner-border spinner-border-sm me-2" role="status"></span>${label}`;
            });
        });
    }

    async function loadNotificationFeed() {
        const listEl = document.getElementById('tfNotifDropdownList');
        const badgeEl = document.getElementById('tfNotifUnreadBadge');
        if (!listEl) return;

        try {
            const res = await fetch('/api/notifications/feed?count=7', { headers: { 'Accept': 'application/json' } });
            if (!res.ok) return;
            const data = await res.json();

            if (badgeEl) {
                if (data.unreadCount > 0) {
                    badgeEl.textContent = data.unreadCount > 99 ? '99+' : String(data.unreadCount);
                    badgeEl.classList.remove('d-none');
                } else {
                    badgeEl.classList.add('d-none');
                }
            }

            if (!data.items || data.items.length === 0) {
                listEl.innerHTML = `
                    <div class="text-center py-4 px-3 text-muted small">
                        <i class="bi bi-bell-slash d-block fs-4 mb-2 opacity-50"></i>
                        You're all caught up!
                    </div>`;
                return;
            }

            listEl.innerHTML = '';
            data.items.forEach(item => {
                const a = document.createElement('a');
                a.href = item.actionUrl || '/Notifications';
                a.className = `tf-notif-item ${item.isRead ? '' : 'unread'}`;
                a.innerHTML = `
                    <div class="pt-1"><i class="bi ${item.isRead ? 'bi-bell text-muted' : 'bi-bell-fill text-primary'}"></i></div>
                    <div class="flex-grow-1 min-w-0">
                        <div class="small fw-semibold text-truncate"></div>
                        <div class="small text-muted text-wrap lh-sm mt-1"></div>
                        <div class="text-muted mt-1" style="font-size: 0.72rem;"></div>
                    </div>
                `;
                a.querySelector('.fw-semibold').textContent = item.title;
                a.querySelector('.text-wrap').textContent = item.message;
                a.querySelector('[style]').textContent = formatShortTime(item.createdAt);

                a.addEventListener('click', async (ev) => {
                    if (!item.isRead) {
                        ev.preventDefault();
                        try {
                            await fetch(`/api/notifications/${item.id}/read`, {
                                method: 'POST',
                                headers: { 'RequestVerificationToken': getCsrfToken() }
                            });
                        } catch { }
                        window.location.href = a.href;
                    }
                });

                listEl.appendChild(a);
            });
        } catch {
            // Silent fail on transient network error
        }
    }

    function formatShortTime(iso) {
        const diffSec = Math.floor((Date.now() - new Date(iso).getTime()) / 1000);
        if (diffSec < 60) return 'Just now';
        if (diffSec < 3600) return `${Math.floor(diffSec / 60)}m ago`;
        if (diffSec < 86400) return `${Math.floor(diffSec / 3600)}h ago`;
        return new Date(iso).toLocaleDateString();
    }

    function initNotifications() {
        const dropdownBtn = document.getElementById('tfNotifDropdownBtn');
        const markAllBtn = document.getElementById('tfMarkAllReadBtn');
        if (!dropdownBtn) return;

        loadNotificationFeed();
        dropdownBtn.addEventListener('click', () => loadNotificationFeed());

        markAllBtn?.addEventListener('click', async (e) => {
            e.preventDefault();
            e.stopPropagation();
            try {
                const res = await fetch('/api/notifications/read-all', {
                    method: 'POST',
                    headers: { 'RequestVerificationToken': getCsrfToken() }
                });
                if (res.ok) {
                    toast('All notifications marked as read.', 'success');
                    loadNotificationFeed();
                }
            } catch {
                toast('Could not mark notifications as read.', 'danger');
            }
        });
    }

    function initDynamicProjectMembers() {
        const projectSelect = document.getElementById('ProjectId');
        const assigneeSelect = document.getElementById('AssignedToId');
        if (!projectSelect || !assigneeSelect || !projectSelect.hasAttribute('data-member-loader')) return;

        projectSelect.addEventListener('change', async () => {
            const projectId = projectSelect.value;
            const currentVal = assigneeSelect.value;
            assigneeSelect.innerHTML = '<option value="">Loading members...</option>';
            assigneeSelect.disabled = true;

            if (!projectId) {
                assigneeSelect.innerHTML = '<option value="">-- Unassigned --</option>';
                assigneeSelect.disabled = false;
                return;
            }

            try {
                const res = await fetch(`/api/projects/${projectId}/members`);
                if (!res.ok) throw new Error('Failed');
                const members = await res.json();

                assigneeSelect.innerHTML = '<option value="">-- Unassigned --</option>';
                members.forEach(m => {
                    const opt = document.createElement('option');
                    opt.value = m.userId;
                    opt.textContent = `${m.fullName} (${m.role})`;
                    if (m.userId === currentVal) opt.selected = true;
                    assigneeSelect.appendChild(opt);
                });
            } catch {
                assigneeSelect.innerHTML = '<option value="">-- Unassigned --</option>';
                toast('Could not load project members.', 'danger');
            } finally {
                assigneeSelect.disabled = false;
            }
        });
    }

    function init() {
        initSidebar();
        initThemeToggle();
        initConfirmModal();
        initLoadingForms();
        initNotifications();
        initDynamicProjectMembers();
    }

    document.addEventListener('DOMContentLoaded', init);

    return {
        getCsrfToken,
        toast,
        refreshNotifications: loadNotificationFeed
    };
})();
