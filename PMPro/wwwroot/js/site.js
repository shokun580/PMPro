// PM Pro — site.js

// ── Theme ─────────────────────────────────────────────────────────────────────
function toggleTheme() {
  const html = document.documentElement;
  const current = html.getAttribute('data-theme');
  const next = current === 'dark' ? 'light' : 'dark';
  html.setAttribute('data-theme', next);
  localStorage.setItem('pmpro_theme', next);
}

(function initTheme() {
  const saved = localStorage.getItem('pmpro_theme') || 'dark';
  document.documentElement.setAttribute('data-theme', saved);
})();

// ── Sidebar toggle (mobile) ───────────────────────────────────────────────────
function toggleSidebar() {
  document.getElementById('sidebar').classList.toggle('open');
}

// ── Confirm dialog ────────────────────────────────────────────────────────────
function confirmAction(msg, formId) {
  if (confirm(msg)) document.getElementById(formId).submit();
}

// ── Quick status update via fetch ─────────────────────────────────────────────
async function quickStatus(taskId, newStatus) {
  const res = await fetch('/Tasks/UpdateStatus', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getAntiForgeryToken() },
    body: JSON.stringify({ taskId, status: newStatus })
  });
  if (res.ok) location.reload();
  else alert('เกิดข้อผิดพลาด');
}

function getAntiForgeryToken() {
  return document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';
}

// ── Avatar color ──────────────────────────────────────────────────────────────
function avatarColor(str) {
  const colors = ['#4f8ef7','#7c5cfc','#00d4aa','#ff6b6b','#ffc107','#22c55e','#f97316','#ec4899'];
  let h = 0;
  for (const c of (str || '')) h = (h * 31 + c.charCodeAt(0)) % colors.length;
  return colors[Math.abs(h)];
}

// ── Chart helpers ─────────────────────────────────────────────────────────────
function chartDefaults() {
  return {
    responsive: true,
    plugins: { legend: { labels: { color: getComputedStyle(document.documentElement).getPropertyValue('--text').trim(), font: { family: 'Sarabun' } } } },
    scales: {
      x: { ticks: { color: getComputedStyle(document.documentElement).getPropertyValue('--text2').trim(), font: { family: 'Sarabun' } }, grid: { color: getComputedStyle(document.documentElement).getPropertyValue('--border').trim() } },
      y: { ticks: { color: getComputedStyle(document.documentElement).getPropertyValue('--text2').trim() }, grid: { color: getComputedStyle(document.documentElement).getPropertyValue('--border').trim() }, beginAtZero: true }
    }
  };
}

// ── Save role permissions ─────────────────────────────────────────────────────
async function saveRolePermissions(roleId) {
  const rows = [];
  document.querySelectorAll(`[data-role="${roleId}"]`).forEach(row => {
    rows.push({
      menuItemId: parseInt(row.dataset.menuId),
      canView:    row.querySelector('.perm-view')?.checked ?? false,
      canCreate:  row.querySelector('.perm-create')?.checked ?? false,
      canEdit:    row.querySelector('.perm-edit')?.checked ?? false,
      canDelete:  row.querySelector('.perm-delete')?.checked ?? false,
      canExport:  row.querySelector('.perm-export')?.checked ?? false,
    });
  });
  const res = await fetch('/Admin/SaveRolePermissions', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getAntiForgeryToken() },
    body: JSON.stringify({ roleId, rows })
  });
  if (res.ok) showToast('✅ บันทึก Permissions สำเร็จ');
  else showToast('❌ เกิดข้อผิดพลาด');
}

function showToast(msg, type = 'success') {
  const t = document.createElement('div');
  t.className = `toast toast-${type}`;
  t.textContent = msg;
  document.body.appendChild(t);
  setTimeout(() => t.style.opacity = '0', 3000);
  setTimeout(() => t.remove(), 3500);
}

// ── Drag & Drop Kanban (basic) ────────────────────────────────────────────────
document.addEventListener('DOMContentLoaded', () => {
  const cards = document.querySelectorAll('.kanban-card[data-task-id]');
  const cols  = document.querySelectorAll('.kanban-tasks[data-status]');

  cards.forEach(card => {
    card.draggable = true;
    card.addEventListener('dragstart', e => {
      e.dataTransfer.setData('taskId', card.dataset.taskId);
      card.style.opacity = '0.5';
    });
    card.addEventListener('dragend', () => card.style.opacity = '1');
  });

  cols.forEach(col => {
    col.addEventListener('dragover', e => { e.preventDefault(); col.style.background = 'var(--surface2)'; });
    col.addEventListener('dragleave', () => col.style.background = '');
    col.addEventListener('drop', async e => {
      e.preventDefault();
      col.style.background = '';
      const taskId = e.dataTransfer.getData('taskId');
      const newStatus = col.dataset.status;
      await quickStatus(parseInt(taskId), newStatus);
    });
  });
});
// Load projects สำหรับ sidebar selector
async function loadProjectSelector() {
  try {
    const res = await fetch('/Projects/GetUserProjects');
    if (!res.ok) return;
    const projects = await res.json();
    const sel = document.getElementById('globalProjectSelect');
    if (!sel) return;
    
    // เก็บ project ที่เลือกอยู่
    const currentId = localStorage.getItem('pmpro_project') || '';
    
    projects.forEach(p => {
      const opt = document.createElement('option');
      opt.value = p.id;
      opt.textContent = p.name;
      if (String(p.id) === currentId) opt.selected = true;
      sel.appendChild(opt);
    });
  } catch(e) {}
}

function switchProject(id) {
  if (!id) return;
  localStorage.setItem('pmpro_project', id);
  // reload หน้าปัจจุบันด้วย projectId ใหม่
  const url = new URL(window.location.href);
  url.searchParams.set('projectId', id);
  window.location.href = url.toString();
}

document.addEventListener('DOMContentLoaded', loadProjectSelector);