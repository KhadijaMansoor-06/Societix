(function () {
  const body = document.body;
  const isMobile = () => window.matchMedia('(max-width: 991.98px)').matches;

  // Restore collapsed state on desktop
  try { if (!isMobile() && localStorage.getItem('sxCollapsed') === '1') body.classList.add('sb-collapsed'); } catch (e) {}

  document.getElementById('sxToggle')?.addEventListener('click', () => {
    if (isMobile()) {
      body.classList.toggle('sb-open');
    } else {
      body.classList.toggle('sb-collapsed');
      try { localStorage.setItem('sxCollapsed', body.classList.contains('sb-collapsed') ? '1' : '0'); } catch (e) {}
    }
  });
  document.getElementById('sxOverlay')?.addEventListener('click', () => body.classList.remove('sb-open'));

  // Charts (only on pages that provide data)
  const data = window.societixData;
  if (!data || typeof Chart === 'undefined') return;

  Chart.defaults.font.family = "'Manrope', sans-serif";
  Chart.defaults.color = '#7B8498';

  const tooltip = {
    backgroundColor: '#172554', padding: 10, cornerRadius: 8,
    titleFont: { weight: '700' }, displayColors: false
  };

  // 1. Participation line chart
  const pc = document.getElementById('participationChart');
  if (pc) {
    const ctx = pc.getContext('2d');
    const grad = ctx.createLinearGradient(0, 0, 0, 290);
    grad.addColorStop(0, 'rgba(53,89,168,.28)');
    grad.addColorStop(1, 'rgba(53,89,168,0)');
    new Chart(ctx, {
      type: 'line',
      data: {
        labels: data.participationLabels,
        datasets: [{
          label: 'Participating students',
          data: data.participationValues,
          borderColor: '#3559A8', backgroundColor: grad, fill: true,
          tension: .4, borderWidth: 3,
          pointBackgroundColor: '#fff', pointBorderColor: '#3559A8', pointBorderWidth: 2, pointRadius: 4, pointHoverRadius: 6
        }]
      },
      options: {
        responsive: true, maintainAspectRatio: false,
        interaction: { mode: 'index', intersect: false },
        plugins: { legend: { display: false }, tooltip: { ...tooltip, callbacks: { label: c => ` ${c.parsed.y} students` } } },
        scales: {
          x: { grid: { display: false }, border: { display: false } },
          y: { beginAtZero: true, border: { display: false }, grid: { color: '#E8EBF2' } }
        }
      }
    });
  }

  // 2. Application status doughnut with total in the centre
  const sc = document.getElementById('statusChart');
  if (sc) {
    const total = data.statusValues.reduce((a, b) => a + b, 0);
    const centre = {
      id: 'centreText',
      afterDraw(chart) {
        const { ctx, chartArea: { left, right, top, bottom } } = chart;
        const x = (left + right) / 2, y = (top + bottom) / 2;
        ctx.save();
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillStyle = '#202B45'; ctx.font = '800 28px Manrope';
        ctx.fillText(total, x, y - 8);
        ctx.fillStyle = '#7B8498'; ctx.font = '500 12px Manrope';
        ctx.fillText('Applications', x, y + 16);
        ctx.restore();
      }
    };
    new Chart(sc, {
      type: 'doughnut',
      data: {
        labels: data.statusLabels,
        datasets: [{
          data: data.statusValues,
          backgroundColor: ['#F59E0B', '#14B8A6', '#EF6B6B'],
          borderColor: '#fff', borderWidth: 3, hoverOffset: 6
        }]
      },
      options: {
        responsive: true, maintainAspectRatio: false, cutout: '70%',
        plugins: {
          legend: { position: 'bottom', labels: { usePointStyle: true, pointStyle: 'circle', padding: 16 } },
          tooltip: { ...tooltip, callbacks: { label: c => ` ${c.label}: ${c.parsed}` } }
        }
      },
      plugins: [centre]
    });
  }
})();