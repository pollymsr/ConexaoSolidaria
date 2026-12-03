const API_BASE = '/api';

let state = {
  token: localStorage.getItem('cs_token') || null,
  user: JSON.parse(localStorage.getItem('cs_user') || 'null'),
  gestorCampaigns: []
};

const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

function showToast(msg, type = 'success') {
  const el = document.getElementById('toast');
  el.textContent = msg;
  el.className = `toast ${type}`;
  setTimeout(() => el.classList.add('hidden'), 4200);
}

function scrollToSection(id) {
  document.getElementById(id)?.scrollIntoView({ behavior: 'smooth' });
}

function openModal(id) { document.getElementById(id).classList.remove('hidden'); }
function closeModal(id) { document.getElementById(id).classList.add('hidden'); }

function openAuthModal(tab = 'login') {
  switchAuthTab(tab);
  openModal('authModal');
}

function switchAuthTab(tab) {
  const isLogin = tab === 'login';
  document.getElementById('loginForm').classList.toggle('hidden', !isLogin);
  document.getElementById('registerForm').classList.toggle('hidden', isLogin);
  document.getElementById('tabLogin').classList.toggle('active', isLogin);
  document.getElementById('tabRegister').classList.toggle('active', !isLogin);
  document.getElementById('authModalTitle').textContent = isLogin ? 'Entrar na Plataforma' : 'Cadastro de Doador';
}

function authHeaders() {
  const headers = { 'Content-Type': 'application/json' };
  if (state.token) headers['Authorization'] = `Bearer ${state.token}`;
  return headers;
}

function updateAuthUI() {
  const loggedIn = !!state.token && !!state.user;
  document.getElementById('btnOpenLogin').classList.toggle('hidden', loggedIn);
  document.getElementById('btnOpenRegister').classList.toggle('hidden', loggedIn);
  document.getElementById('userChip').classList.toggle('hidden', !loggedIn);

  const gestorSection = document.getElementById('gestorSection');
  const donorHistorySection = document.getElementById('donorHistorySection');

  if (loggedIn) {
    document.getElementById('userBadgeRole').textContent = state.user.role;
    document.getElementById('userDisplayName').textContent = state.user.nomeCompleto;
    gestorSection.classList.toggle('hidden', state.user.role !== 'GestorONG');
    donorHistorySection.classList.toggle('hidden', state.user.role !== 'Doador');

    if (state.user.role === 'GestorONG') loadGestorCampaigns();
    if (state.user.role === 'Doador') loadMyDonations();
  } else {
    gestorSection.classList.add('hidden');
    donorHistorySection.classList.add('hidden');
  }
}

function saveSession(authResponse) {
  state.token = authResponse.token;
  state.user = authResponse.usuario;
  localStorage.setItem('cs_token', state.token);
  localStorage.setItem('cs_user', JSON.stringify(state.user));
  updateAuthUI();
}

function logout() {
  state.token = null;
  state.user = null;
  localStorage.removeItem('cs_token');
  localStorage.removeItem('cs_user');
  updateAuthUI();
  loadTransparencyPanel();
  showToast('Sessão encerrada.', 'success');
}

async function handleLogin(e) {
  e.preventDefault();
  try {
    const res = await fetch(`${API_BASE}/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        email: document.getElementById('loginEmail').value,
        senha: document.getElementById('loginPassword').value
      })
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.erro || 'Erro ao fazer login.');
    saveSession(data);
    closeModal('authModal');
    loadTransparencyPanel();
    showToast(`Bem-vindo(a), ${data.usuario.nomeCompleto}!`);
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function handleRegister(e) {
  e.preventDefault();
  try {
    const res = await fetch(`${API_BASE}/auth/register`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        nomeCompleto: document.getElementById('regName').value,
        email: document.getElementById('regEmail').value,
        cpf: document.getElementById('regCpf').value,
        senha: document.getElementById('regPassword').value
      })
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.erro || 'Erro ao cadastrar doador.');
    saveSession(data);
    closeModal('authModal');
    loadTransparencyPanel();
    showToast('Cadastro realizado com sucesso! Agora você já pode doar.');
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function loadTransparencyPanel() {
  const grid = document.getElementById('transparencyGrid');
  try {
    const res = await fetch(`${API_BASE}/transparencia`);
    const cacheStatus = res.headers.get('X-Cache') || 'LIVE';
    document.getElementById('statCacheStatus').textContent = cacheStatus;

    const campaigns = await res.json();
    document.getElementById('statActiveCount').textContent = campaigns.length;

    const totalRaised = campaigns.reduce((acc, c) => acc + Number(c.valorTotalArrecadado || 0), 0);
    document.getElementById('statTotalRaised').textContent = brl.format(totalRaised);

    if (!campaigns.length) {
      grid.innerHTML = '<div class="empty-state">Nenhuma campanha ativa no momento.</div>';
      return;
    }

    grid.innerHTML = campaigns.map(c => {
      const pct = Math.min(100, Number(c.percentualAtingido || 0));
      const canDonate = state.user?.role === 'Doador';
      const donateBtn = canDonate
        ? `<button class="btn btn-primary full-width" onclick="openDonationModal('${c.id}', '${escapeHtml(c.titulo)}')">Fazer Doação</button>`
        : (!state.user
            ? `<button class="btn btn-outline full-width" onclick="openAuthModal('register')">Cadastre-se como Doador</button>`
            : `<button class="btn btn-outline full-width" disabled>Logado como GestorONG</button>`);

      return `
        <article class="card">
          <div class="card-top">
            <h4>${escapeHtml(c.titulo)}</h4>
            <span class="status-pill status-Ativa">Ativa</span>
          </div>
          <p class="muted">${escapeHtml(c.descricao)}</p>
          <div class="progress-track">
            <div class="progress-fill" style="width: ${pct}%"></div>
          </div>
          <div class="metrics-row">
            <span>Arrecadado: <strong>${brl.format(c.valorTotalArrecadado)}</strong></span>
            <span>Meta: <strong>${brl.format(c.metaFinanceira)}</strong></span>
          </div>
          <div class="muted" style="font-size:0.8rem">
            ${pct.toFixed(1)}% da meta • Encerra em ${new Date(c.dataFim).toLocaleDateString('pt-BR')}
          </div>
          <div class="card-actions">${donateBtn}</div>
        </article>
      `;
    }).join('');
  } catch (err) {
    grid.innerHTML = `<div class="empty-state">Não foi possível carregar o Painel de Transparência.</div>`;
  }
}

async function loadGestorCampaigns() {
  const grid = document.getElementById('gestorCampaignsGrid');
  try {
    const res = await fetch(`${API_BASE}/campanhas`, { headers: authHeaders() });
    if (!res.ok) return;
    const campaigns = await res.json();
    state.gestorCampaigns = campaigns;

    if (!campaigns.length) {
      grid.innerHTML = '<div class="empty-state">Nenhuma campanha cadastrada ainda.</div>';
      return;
    }

    grid.innerHTML = campaigns.map(c => `
      <article class="card">
        <div class="card-top">
          <h4>${escapeHtml(c.titulo)}</h4>
          <span class="status-pill status-${c.status}">${c.status}</span>
        </div>
        <p class="muted">${escapeHtml(c.descricao)}</p>
        <div class="metrics-row">
          <span>Arrecadado: <strong>${brl.format(c.valorTotalArrecadado)}</strong></span>
          <span>Meta: <strong>${brl.format(c.metaFinanceira)}</strong></span>
        </div>
        <div class="card-actions">
          <button class="btn btn-outline full-width" onclick="editCampaign('${c.id}')">Editar Campanha</button>
        </div>
      </article>
    `).join('');
  } catch { }
}

function openDonationModal(id, titulo) {
  document.getElementById('donationCampaignId').value = id;
  document.getElementById('donationCampaignName').textContent = `Campanha: ${titulo}`;
  document.getElementById('donationAmount').value = '';
  openModal('donationModal');
}

function setDonationAmount(val) {
  document.getElementById('donationAmount').value = val;
}

async function handleDonation(e) {
  e.preventDefault();
  try {
    const idCampanha = document.getElementById('donationCampaignId').value;
    const valorDoacao = Number(document.getElementById('donationAmount').value);

    const res = await fetch(`${API_BASE}/doacoes`, {
      method: 'POST',
      headers: authHeaders(),
      body: JSON.stringify({ idCampanha, valorDoacao })
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.erro || 'Erro ao enviar doação.');

    closeModal('donationModal');
    showToast('Intenção enviada ao RabbitMQ! Atualizando painel após processamento do Worker...');
    setTimeout(() => {
      loadTransparencyPanel();
      loadMyDonations();
    }, 1500);
  } catch (err) {
    showToast(err.message, 'error');
  }
}

async function loadMyDonations() {
  const tbody = document.getElementById('donorHistoryBody');
  try {
    const res = await fetch(`${API_BASE}/doacoes/minhas`, { headers: authHeaders() });
    if (!res.ok) return;
    const items = await res.json();
    if (!items.length) {
      tbody.innerHTML = '<tr><td colspan="4" class="muted">Nenhuma doação processada ainda.</td></tr>';
      return;
    }
    tbody.innerHTML = items.map(d => `
      <tr>
        <td>${new Date(d.processadaEmUtc).toLocaleString('pt-BR')}</td>
        <td><code>${d.campanhaId}</code></td>
        <td><strong>${brl.format(d.valorDoacao)}</strong></td>
        <td><code>${d.eventoId}</code></td>
      </tr>
    `).join('');
  } catch { }
}

function openCampaignModal() {
  document.getElementById('campId').value = '';
  document.getElementById('campTitulo').value = '';
  document.getElementById('campDescricao').value = '';
  const now = new Date();
  const nextMonth = new Date(now.getTime() + 30 * 24 * 60 * 60 * 1000);
  document.getElementById('campInicio').value = toLocalInput(now);
  document.getElementById('campFim').value = toLocalInput(nextMonth);
  document.getElementById('campMeta').value = '';
  document.getElementById('campStatus').value = 'Ativa';
  document.getElementById('campaignModalTitle').textContent = 'Nova Campanha';
  openModal('campaignModal');
}

function editCampaign(id) {
  const c = state.gestorCampaigns.find(x => x.id === id);
  if (!c) return;
  document.getElementById('campId').value = c.id;
  document.getElementById('campTitulo').value = c.titulo;
  document.getElementById('campDescricao').value = c.descricao;
  document.getElementById('campInicio').value = toLocalInput(new Date(c.dataInicio));
  document.getElementById('campFim').value = toLocalInput(new Date(c.dataFim));
  document.getElementById('campMeta').value = c.metaFinanceira;
  document.getElementById('campStatus').value = c.status;
  document.getElementById('campaignModalTitle').textContent = 'Editar Campanha';
  openModal('campaignModal');
}

async function handleSaveCampaign(e) {
  e.preventDefault();
  const id = document.getElementById('campId').value;
  const payload = {
    titulo: document.getElementById('campTitulo').value,
    descricao: document.getElementById('campDescricao').value,
    dataInicio: new Date(document.getElementById('campInicio').value).toISOString(),
    dataFim: new Date(document.getElementById('campFim').value).toISOString(),
    metaFinanceira: Number(document.getElementById('campMeta').value),
    status: document.getElementById('campStatus').value
  };

  try {
    const url = id ? `${API_BASE}/campanhas/${id}` : `${API_BASE}/campanhas`;
    const method = id ? 'PUT' : 'POST';
    const res = await fetch(url, {
      method,
      headers: authHeaders(),
      body: JSON.stringify(payload)
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.erro || 'Erro ao salvar campanha.');

    closeModal('campaignModal');
    showToast(id ? 'Campanha atualizada com sucesso!' : 'Campanha criada com sucesso!');
    loadGestorCampaigns();
    loadTransparencyPanel();
  } catch (err) {
    showToast(err.message, 'error');
  }
}

function toLocalInput(date) {
  const pad = n => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function escapeHtml(str) {
  return String(str || '').replace(/[&<>"']/g, m => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m]));
}

updateAuthUI();
loadTransparencyPanel();
