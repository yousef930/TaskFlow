(function () {
    let statusChart = null;
    let priorityChart = null;
    let cachedAnalytics = null;

    function getChartColors() {
        const isDark = document.documentElement.getAttribute('data-theme') === 'dark';
        return {
            text: isDark ? '#cbd5e1' : '#475569',
            grid: isDark ? 'rgba(148, 163, 184, 0.14)' : 'rgba(148, 163, 184, 0.2)'
        };
    }

    function renderCharts(data) {
        if (typeof Chart === 'undefined' || !data) return;
        const colors = getChartColors();

        const statusCanvas = document.getElementById('tfStatusChart');
        if (statusCanvas && data.statusDistribution) {
            if (statusChart) statusChart.destroy();
            const total = data.statusDistribution.reduce((sum, x) => sum + x.value, 0);

            statusChart = new Chart(statusCanvas, {
                type: 'doughnut',
                data: {
                    labels: data.statusDistribution.map(x => x.label),
                    datasets: [{
                        data: total > 0 ? data.statusDistribution.map(x => x.value) : [1],
                        backgroundColor: total > 0 ? data.statusDistribution.map(x => x.color) : ['#cbd5e1'],
                        borderWidth: 0,
                        hoverOffset: 4
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    cutout: '68%',
                    plugins: {
                        legend: {
                            position: 'bottom',
                            labels: {
                                color: colors.text,
                                usePointStyle: true,
                                padding: 16,
                                font: { family: 'Inter, sans-serif', size: 12 }
                            }
                        },
                        tooltip: {
                            enabled: total > 0
                        }
                    }
                }
            });
        }

        const priorityCanvas = document.getElementById('tfPriorityChart');
        if (priorityCanvas && data.priorityDistribution) {
            if (priorityChart) priorityChart.destroy();

            priorityChart = new Chart(priorityCanvas, {
                type: 'bar',
                data: {
                    labels: data.priorityDistribution.map(x => x.label),
                    datasets: [{
                        label: 'Tasks',
                        data: data.priorityDistribution.map(x => x.value),
                        backgroundColor: data.priorityDistribution.map(x => x.color),
                        borderRadius: 6,
                        maxBarThickness: 42
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    plugins: {
                        legend: { display: false }
                    },
                    scales: {
                        x: {
                            grid: { display: false },
                            ticks: { color: colors.text, font: { family: 'Inter, sans-serif', size: 12 } }
                        },
                        y: {
                            beginAtZero: true,
                            ticks: {
                                stepSize: 1,
                                precision: 0,
                                color: colors.text,
                                font: { family: 'Inter, sans-serif', size: 12 }
                            },
                            grid: { color: colors.grid }
                        }
                    }
                }
            });
        }
    }

    async function loadAnalytics() {
        const statusCanvas = document.getElementById('tfStatusChart');
        const priorityCanvas = document.getElementById('tfPriorityChart');
        if (!statusCanvas && !priorityCanvas) return;

        try {
            const res = await fetch('/api/dashboard/analytics', { headers: { 'Accept': 'application/json' } });
            if (!res.ok) return;
            cachedAnalytics = await res.json();
            renderCharts(cachedAnalytics);
        } catch {
            // Fallback silently if offline
        }
    }

    document.addEventListener('DOMContentLoaded', loadAnalytics);
    window.addEventListener('taskflow:theme-changed', () => {
        if (cachedAnalytics) renderCharts(cachedAnalytics);
    });
})();
