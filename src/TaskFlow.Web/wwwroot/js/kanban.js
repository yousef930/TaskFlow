(function () {
    document.addEventListener('DOMContentLoaded', () => {
        const columns = document.querySelectorAll('.tf-kanban-col-body');
        if (!columns.length || typeof Sortable === 'undefined') return;

        const statusIndicator = document.getElementById('tfKanbanSyncStatus');

        function updateColumnCounts() {
            document.querySelectorAll('.tf-kanban-column').forEach(col => {
                const body = col.querySelector('.tf-kanban-col-body');
                const badge = col.querySelector('.tf-kanban-count');
                const emptyHint = col.querySelector('.tf-kanban-empty');
                const cardCount = body ? body.querySelectorAll('.tf-kanban-card').length : 0;

                if (badge) badge.textContent = String(cardCount);
                if (emptyHint) emptyHint.classList.toggle('d-none', cardCount > 0);
            });
        }

        function setSyncState(text, visible = true) {
            if (!statusIndicator) return;
            statusIndicator.textContent = text;
            statusIndicator.classList.toggle('d-none', !visible);
        }

        columns.forEach(columnEl => {
            new Sortable(columnEl, {
                group: 'taskflow-kanban',
                animation: 180,
                ghostClass: 'tf-kanban-ghost',
                chosenClass: 'tf-kanban-chosen',
                draggable: '.tf-kanban-card[data-can-move="true"]',
                filter: 'a, button',
                preventOnFilter: false,
                onEnd: async (evt) => {
                    const cardEl = evt.item;
                    const taskId = parseInt(cardEl.getAttribute('data-task-id'), 10);
                    const targetStatus = parseInt(evt.to.getAttribute('data-status-value'), 10);
                    const targetOrderIndex = evt.newIndex;

                    if (evt.from === evt.to && evt.oldIndex === evt.newIndex) return;

                    updateColumnCounts();
                    setSyncState('Saving changes...', true);

                    try {
                        const response = await fetch('/api/kanban/move', {
                            method: 'POST',
                            headers: {
                                'Content-Type': 'application/json',
                                'RequestVerificationToken': window.TaskFlow.getCsrfToken()
                            },
                            body: JSON.stringify({
                                taskId,
                                targetStatus,
                                targetOrderIndex
                            })
                        });

                        if (!response.ok) {
                            const errData = await response.json().catch(() => ({}));
                            throw new Error(errData.error || 'Could not update task status.');
                        }

                        const updated = await response.json();
                        // Update overdue indicator if moved to Done (3)
                        cardEl.classList.toggle('tf-card-overdue', Boolean(updated.isOverdue));
                        const overduePill = cardEl.querySelector('.tf-overdue-pill');
                        if (overduePill) {
                            overduePill.classList.toggle('d-none', !updated.isOverdue);
                        }

                        setSyncState('All changes saved', true);
                        setTimeout(() => setSyncState('', false), 2200);
                        window.TaskFlow.toast(`Moved "${updated.title}" to ${evt.to.getAttribute('data-status-label')}.`, 'success');
                        window.TaskFlow.refreshNotifications();
                    } catch (err) {
                        // Revert DOM move on server failure
                        const originalParent = evt.from;
                        const referenceNode = originalParent.children[evt.oldIndex] || null;
                        originalParent.insertBefore(cardEl, referenceNode);
                        updateColumnCounts();
                        setSyncState('', false);
                        window.TaskFlow.toast(err.message || 'Failed to save Kanban update.', 'danger');
                    }
                }
            });
        });

        updateColumnCounts();
    });
})();
