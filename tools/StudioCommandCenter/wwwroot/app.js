(() => {
  const state = {
    overview: null,
    activeProfile: '',
    activeTab: 'overview',
    desiredMods: new Set(),
    // Release
    releaseMeta: null,
    candidates: [],
    releaseSelected: new Map(), // name -> bump
    releaseFocusMod: null,
    releaseRunPoll: null,
    lastReleaseErrorText: '',
    relUnreleasedBaseline: '',
    relSaveTimer: null,
    // Changelogs
    changelogs: [],
    clMode: 'chronological',
    // Configs
    cfgMod: 'VikingWeapons',
    cfgData: null,
    cfgSourceEdits: new Map(), // key -> newValue
    cfgCfgEdits: new Map(),    // key -> newValue
    cfgCollapsed: new Set(),
    // Planning (dual pane drag-and-drop cards)
    planningTargets: [],
    planningId: 'studio',
    planningPair: null,
    rmMode: 'cards',
    blMode: 'cards',
    rmPreamble: '',
    blPreamble: '',
    rmCards: [],
    blCards: [],
    editingCard: null, // { pane, id }
    dragCard: null,    // { pane, id }
    planBaseline: { rm: '', bl: '' },
    planHistory: [],
    planHistoryIdx: -1,
    planSaveTimers: { rm: null, bl: null },
    rmDirty: false,
    blDirty: false,
    // Tools
    tools: [],
    // Jobs
    activeJobId: null,
    eventSource: null
  };

  const $ = (sel) => document.querySelector(sel);
  const $$ = (sel) => Array.from(document.querySelectorAll(sel));
  const esc = (s) => String(s ?? '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const keyOf = (sec, key) => `${sec}\u001F${key}`;

  function modInitials(name) {
    const caps = (name || '').match(/[A-Z]/g);
    if (caps && caps.length >= 2) return caps.slice(0, 2).join('');
    return (name || '?').slice(0, 2).toUpperCase();
  }

  function modIconHtml(name, hasIcon, size = 28) {
    if (hasIcon) {
      return `<img class="mod-icon" src="/api/mods/${encodeURIComponent(name)}/icon" alt="" style="width:${size}px;height:${size}px" loading="lazy" />`;
    }
    const fs = Math.max(9, Math.round(size * 0.4));
    return `<span class="mod-icon-fallback" style="width:${size}px;height:${size}px;font-size:${fs}px">${esc(modInitials(name))}</span>`;
  }

  async function api(url, opts = {}) {
    const res = await fetch(url, {
      headers: { 'Content-Type': 'application/json', ...(opts.headers || {}) },
      ...opts
    });
    if (!res.ok) {
      let msg = `${res.status} ${res.statusText}`;
      try { const j = await res.json(); if (j.error) msg = j.error; } catch {}
      throw new Error(msg);
    }
    return res.json();
  }

  function toast(msg, kind = '') {
    const el = document.createElement('div');
    el.className = `toast ${kind}`;
    el.textContent = msg;
    $('#toasts').appendChild(el);
    setTimeout(() => el.remove(), 4200);
  }

  function fmtDate(iso) {
    if (!iso) return '—';
    const d = new Date(iso);
    return isNaN(d.getTime()) ? iso : d.toLocaleString();
  }

  function valuesEqual(a, b, valueType) {
    const sa = String(a ?? '').trim();
    const sb = String(b ?? '').trim();
    if (valueType === 'Single' || valueType === 'Double') {
      const na = parseFloat(sa), nb = parseFloat(sb);
      if (!isNaN(na) && !isNaN(nb)) return Math.abs(na - nb) < 1e-4;
    }
    if (valueType === 'Int32') {
      const na = parseInt(sa, 10), nb = parseInt(sb, 10);
      if (!isNaN(na) && !isNaN(nb)) return na === nb;
    }
    if (valueType === 'Boolean' || valueType === 'Enum') {
      return sa.toLowerCase() === sb.toLowerCase();
    }
    if (valueType === 'KeyboardShortcut') {
      const norm = (x) => (!x || x.toLowerCase() === 'not set') ? 'none' : x.split('+').map(p => p.trim().toLowerCase()).join('+');
      return norm(sa) === norm(sb);
    }
    return sa === sb;
  }

  function highlightMatches(root, phrase) {
    if (!phrase) return;
    const lowerPhrase = phrase.toLowerCase();
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, null);
    const nodes = [];
    let n;
    while ((n = walker.nextNode())) {
      if (n.nodeValue && n.nodeValue.toLowerCase().includes(lowerPhrase) &&
          !n.parentElement.closest('mark')) {
        nodes.push(n);
      }
    }
    nodes.forEach(textNode => {
      const text = textNode.nodeValue;
      const lower = text.toLowerCase();
      const frag = document.createDocumentFragment();
      let idx = 0, pos;
      while ((pos = lower.indexOf(lowerPhrase, idx)) !== -1) {
        if (pos > idx) frag.appendChild(document.createTextNode(text.slice(idx, pos)));
        const mark = document.createElement('mark');
        mark.className = 'search-hit';
        mark.textContent = text.slice(pos, pos + phrase.length);
        frag.appendChild(mark);
        idx = pos + phrase.length;
      }
      if (idx < text.length) frag.appendChild(document.createTextNode(text.slice(idx)));
      textNode.parentNode.replaceChild(frag, textNode);
    });
  }

  // --- Tabs ---
  function switchTab(tab) {
    state.activeTab = tab;
    $$('#main-tabs .tab').forEach(b => b.classList.toggle('active', b.dataset.tab === tab));
    $$('.panel').forEach(p => p.classList.toggle('active', p.id === `tab-${tab}`));
    if (tab === 'overview') loadOverview(false);
    if (tab === 'release') loadReleaseCandidates();
    if (tab === 'changelogs') loadChangelogs();
    if (tab === 'configs') loadConfigs(state.cfgMod);
    if (tab === 'roadmaps') loadPlanningTargets(state.planningId);
    if (tab === 'tools') loadTools();
  }
  $$('#main-tabs .tab').forEach(b => b.addEventListener('click', () => switchTab(b.dataset.tab)));

  // --- Profile Switcher ---
  $('#global-profile-select').addEventListener('change', async (e) => {
    const profile = e.target.value;
    try {
      await api('/api/profile/active', { method: 'POST', body: JSON.stringify({ profile }) });
      state.activeProfile = profile;
      toast(`Active Gale profile switched to ${profile}`, 'ok');
      if (state.activeTab === 'overview') loadOverview(false);
      if (state.activeTab === 'configs') loadConfigs(state.cfgMod);
    } catch (err) { toast(err.message, 'err'); }
  });
  $('#btn-refresh-ts').addEventListener('click', () => loadOverview(true));

  // --- Console Drawer & SSE ---
  function setConsoleOpen(open) { $('#console-drawer').classList.toggle('collapsed', !open); }
  $('#btn-toggle-console').addEventListener('click', () => $('#console-drawer').classList.toggle('collapsed'));
  $('#btn-console-close').addEventListener('click', () => setConsoleOpen(false));

  function attachJob(job, onComplete) {
    if (!job || !job.id) return;
    state.activeJobId = job.id;
    setConsoleOpen(true);
    $('#console-job-title').textContent = job.title;
    setJobDot(job.status);
    $('#console-output').textContent = '';

    if (state.eventSource) { state.eventSource.close(); state.eventSource = null; }
    const es = new EventSource(`/api/jobs/${job.id}/stream`);
    state.eventSource = es;
    const out = $('#console-output');

    es.onmessage = (ev) => {
      try {
        const data = JSON.parse(ev.data);
        out.textContent += data.line + '\n';
        out.scrollTop = out.scrollHeight;
      } catch {}
    };
    es.addEventListener('done', (ev) => {
      try {
        const data = JSON.parse(ev.data);
        setJobDot(data.status);
        toast(`${job.title}: ${data.status}`, data.status === 'succeeded' ? 'ok' : 'err');
        if (onComplete) onComplete(data.status === 'succeeded');
      } catch {}
      es.close();
      state.eventSource = null;
      refreshJobList();
      if (state.activeTab === 'overview') loadOverview(false);
      if (state.activeTab === 'tools') loadTools();
      if (state.activeTab === 'release') loadReleaseCandidates();
    });
    es.onerror = () => { es.close(); state.eventSource = null; };
    refreshJobList();
  }

  function setJobDot(status) {
    $('#console-job-status').textContent = status;
    ['#console-dot', '#console-header-dot'].forEach(sel => {
      $(sel).className = 'status-dot ' + (status === 'running' || status === 'succeeded' || status === 'failed' ? status : '');
    });
  }

  async function refreshJobList() {
    try {
      const jobs = await api('/api/jobs');
      $('#console-job-select').innerHTML = jobs.map(j =>
        `<option value="${esc(j.id)}" ${j.id === state.activeJobId ? 'selected' : ''}>${esc(j.title)} [${esc(j.status)}]</option>`
      ).join('');
    } catch {}
  }

  $('#console-job-select').addEventListener('change', async (e) => {
    if (!e.target.value) return;
    try {
      const job = await api(`/api/jobs/${e.target.value}`);
      state.activeJobId = job.id;
      $('#console-job-title').textContent = job.title;
      setJobDot(job.status);
      $('#console-output').textContent = (job.lines || []).join('\n');
    } catch {}
  });

  // --- TAB 1: OVERVIEW ---
  async function loadOverview(refreshTs) {
    try {
      const q = `?refresh=${refreshTs ? 'true' : 'false'}${state.activeProfile ? `&profile=${encodeURIComponent(state.activeProfile)}` : ''}`;
      const data = await api(`/api/overview${q}`);
      state.overview = data;
      state.activeProfile = data.activeProfile;
      state.desiredMods = new Set(data.mods.filter(m => m.desiredDeployed).map(m => m.name));

      $('#repo-sub').textContent = data.workspaceRoot;
      const tsStatus = data.thunderstoreOffline
        ? 'Thunderstore offline/cached'
        : (data.thunderstoreLastUpdated ? `Thunderstore synced ${fmtDate(data.thunderstoreLastUpdated)}` : 'Thunderstore ready');
      $('#overview-meta').textContent = `${data.mods.length} mods · ${state.desiredMods.size} enabled for ${data.activeProfile} · ${tsStatus}`;

      $('#global-profile-select').innerHTML = data.profiles.map(p =>
        `<option value="${esc(p.name)}" ${p.name === data.activeProfile ? 'selected' : ''}>${esc(p.name)} (${p.deployedLocalCount} dev)</option>`
      ).join('');

      populateModSelectors(data.mods);
      renderOverviewTable();
    } catch (err) { toast(`Overview failed: ${err.message}`, 'err'); }
  }

  function populateModSelectors(mods) {
    const cfgSel = $('#cfg-mod-select');
    if (cfgSel.options.length === 0) {
      cfgSel.innerHTML = mods.map(m => `<option value="${esc(m.name)}" ${m.name === state.cfgMod ? 'selected' : ''}>${esc(m.name)}</option>`).join('');
    }
    const clSel = $('#cl-mod-filter');
    if (clSel.options.length === 0) {
      clSel.innerHTML = `<option value="">All mods</option>` + mods.map(m => `<option value="${esc(m.name)}">${esc(m.name)}</option>`).join('');
    }
  }

  function statusBadge(m) {
    let html;
    if (m.deploymentStatus === 'Deployed') html = `<span class="pill pill-green">Deployed</span>`;
    else if (m.deploymentStatus === 'DeployedStale') html = `<span class="pill pill-amber">Deployed stale</span>`;
    else html = `<span class="pill pill-muted">Not deployed</span>`;

    if (m.hasThunderstoreCopy) {
      html += ` <span class="pill pill-red" title="Thunderstore package also exists in this profile">⚠ TS copy</span>`;
    }
    return html;
  }

  function renderOverviewTable() {
    if (!state.overview) return;
    const filter = ($('#overview-search').value || '').toLowerCase().trim();
    const rows = state.overview.mods
      .filter(m => !filter || m.name.toLowerCase().includes(filter) || (m.description || '').toLowerCase().includes(filter))
      .map(m => {
        const changeBadges = [];
        if (m.dirtyFiles > 0) changeBadges.push(`<span class="pill pill-amber">${m.dirtyFiles} dirty</span>`);
        if (m.commitsSinceTag > 0) changeBadges.push(`<span class="pill pill-blue">${m.commitsSinceTag} commit${m.commitsSinceTag > 1 ? 's' : ''}</span>`);
        if (m.hasUnreleasedNotes) changeBadges.push(`<span class="pill pill-gold">unreleased.md</span>`);

        const depChips = [
          ...m.hardDeps.map(d => `<span class="pill pill-muted" title="Hard dependency">${esc(d)}</span>`),
          ...m.softDeps.map(d => `<span class="pill pill-muted" style="opacity:.7" title="Soft dependency">${esc(d)}?</span>`)
        ].join('') || '<span class="muted small">—</span>';

        const localCls = m.versionAheadOfThunderstore ? 'pill-gold' : 'pill-muted';
        const tsText = m.thunderstoreVersion ? `v${esc(m.thunderstoreVersion)}` : 'Unpublished';
        const desired = state.desiredMods.has(m.name);
        const isCurrentlyLocal = m.deploymentStatus !== 'NotDeployed';
        let deltaPill = '';
        if (desired && !isCurrentlyLocal) deltaPill = `<span class="pill pill-green">+ deploy</span>`;
        else if (!desired && isCurrentlyLocal) deltaPill = `<span class="pill pill-red">− remove</span>`;

        return `
          <tr>
            <td class="mono muted small">${m.order}</td>
            <td>
              <div class="mod-cell">
                ${modIconHtml(m.name, m.hasIcon, 30)}
                <div>
                  <div class="mod-cell-name">${esc(m.name)}</div>
                  ${changeBadges.length ? `<div class="mod-cell-badges">${changeBadges.join('')}</div>` : ''}
                </div>
              </div>
            </td>
            <td><div class="deps-cell">${depChips}</div></td>
            <td><span class="pill ${localCls} mono">v${esc(m.localVersion)}</span></td>
            <td class="mono small muted">${tsText}</td>
            <td><div class="status-cell">${statusBadge(m)}</div></td>
            <td>
              <div class="toggle-wrap">
                <label class="switch" title="Include ${esc(m.name)} in ${esc(state.activeProfile)}">
                  <input type="checkbox" data-deploy-toggle="${esc(m.name)}" ${desired ? 'checked' : ''} />
                  <span class="slider"></span>
                </label>
                ${deltaPill}
              </div>
            </td>
            <td class="right">
              <div class="actions-cell">
                <button class="btn btn-sm btn-ghost" data-act="configs" data-mod="${esc(m.name)}">Configs</button>
                <button class="btn btn-sm btn-ghost" data-act="roadmap" data-mod="${esc(m.name)}">Roadmap</button>
              </div>
            </td>
          </tr>`;
      }).join('');
    $('#overview-tbody').innerHTML = rows;
  }

  async function persistDesiredMods() {
    try {
      await api('/api/profile/desired', {
        method: 'PUT',
        body: JSON.stringify({ profile: state.activeProfile, desiredMods: Array.from(state.desiredMods) })
      });
      if (state.overview) {
        $('#overview-meta').textContent = `${state.overview.mods.length} mods · ${state.desiredMods.size} enabled for ${state.activeProfile} · ${state.overview.thunderstoreOffline ? 'Thunderstore offline/cached' : 'Thunderstore ready'}`;
      }
    } catch (err) { toast(`Failed to save profile intent: ${err.message}`, 'err'); }
  }

  $('#overview-search').addEventListener('input', renderOverviewTable);
  $('#overview-tbody').addEventListener('change', (e) => {
    const chk = e.target.closest('input[data-deploy-toggle]');
    if (!chk || !state.overview) return;
    const modName = chk.dataset.deployToggle;
    const modMap = new Map(state.overview.mods.map(m => [m.name, m]));

    if (chk.checked) {
      // Enable mod + transitive hardDeps
      const addedDeps = [];
      const queue = [modName];
      while (queue.length) {
        const cur = queue.shift();
        if (!state.desiredMods.has(cur)) {
          state.desiredMods.add(cur);
          if (cur !== modName) addedDeps.push(cur);
        }
        const info = modMap.get(cur);
        if (info) info.hardDeps.forEach(d => { if (!state.desiredMods.has(d)) queue.push(d); });
      }
      if (addedDeps.length) toast(`Enabled ${modName} (+ dependencies: ${addedDeps.join(', ')})`, 'ok');
    } else {
      // Disable mod + any enabled mods that hard-depend on it
      const removedDeps = [];
      const queue = [modName];
      while (queue.length) {
        const cur = queue.shift();
        if (state.desiredMods.has(cur)) {
          state.desiredMods.delete(cur);
          if (cur !== modName) removedDeps.push(cur);
        }
        state.overview.mods.forEach(other => {
          if (state.desiredMods.has(other.name) && other.hardDeps.includes(cur)) {
            queue.push(other.name);
          }
        });
      }
      if (removedDeps.length) toast(`Disabled ${modName} (and dependents: ${removedDeps.join(', ')})`, 'ok');
    }
    renderOverviewTable();
    persistDesiredMods();
  });

  $('#overview-tbody').addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-act]');
    if (!btn) return;
    const { act, mod } = btn.dataset;
    if (act === 'configs') {
      state.cfgMod = mod;
      $('#cfg-mod-select').value = mod;
      switchTab('configs');
    } else if (act === 'roadmap') {
      state.planningId = `mod:${mod}`;
      switchTab('roadmaps');
    }
  });

  $('#btn-ov-all-on').addEventListener('click', () => {
    if (!state.overview) return;
    state.overview.mods.forEach(m => state.desiredMods.add(m.name));
    renderOverviewTable();
    persistDesiredMods();
  });

  $('#btn-ov-all-off').addEventListener('click', () => {
    state.desiredMods.clear();
    renderOverviewTable();
    persistDesiredMods();
  });

  async function applyProfile(rebuild) {
    try {
      const res = await api('/api/profile/apply', {
        method: 'POST',
        body: JSON.stringify({ profile: state.activeProfile, desiredMods: Array.from(state.desiredMods), rebuild })
      });
      if (res.removedMods?.length) toast(`Removed ${res.removedMods.length} mod(s): ${res.removedMods.join(', ')}`, 'ok');
      if (res.buildJob) attachJob(res.buildJob);
      else loadOverview(false);
    } catch (err) { toast(err.message, 'err'); }
  }
  $('#btn-ov-apply').addEventListener('click', () => applyProfile(false));
  $('#btn-ov-rebuild').addEventListener('click', () => applyProfile(true));

  // --- TAB 2: RELEASE ---
  function nextVersionPreview(ver, bump) {
    const m = String(ver || '0.0.0').split('-')[0].match(/^(\d+)\.(\d+)\.(\d+)/);
    if (!m) return ver;
    const maj = +m[1], min = +m[2], pat = +m[3];
    if (bump === 'Major') return `${maj + 1}.0.0`;
    if (bump === 'Minor') return `${maj}.${min + 1}.0`;
    if (bump === 'Patch') return `${maj}.${min}.${pat + 1}`;
    return ver;
  }

  async function loadReleaseCandidates() {
    try {
      const res = await api('/api/release/candidates');
      state.releaseMeta = res;
      state.candidates = res.candidates || [];
      const changedCount = state.candidates.filter(c => c.hasChangesSinceRelease).length;
      const tokText = res.hasTcliToken ? 'Token ready' : 'Token missing';
      $('#release-meta').textContent = `Branch: ${res.currentBranch} · ${changedCount} mod(s) changed since last tag · Thunderstore: ${tokText}`;
      renderReleaseList();
      renderReleaseSummary();
      if (state.releaseFocusMod) renderReleaseEditor(state.releaseFocusMod);
    } catch (err) { toast(`Release load failed: ${err.message}`, 'err'); }
  }

  function renderReleaseList() {
    $('#release-mod-list').innerHTML = state.candidates.map(c => {
      const isSel = state.releaseSelected.has(c.name);
      const bump = state.releaseSelected.get(c.name) || 'Keep';
      const targetVer = nextVersionPreview(c.localVersion, bump);
      const focused = state.releaseFocusMod === c.name;
      const badge = c.hasChangesSinceRelease ? `<span class="pill pill-gold">Changed</span>` : `<span class="pill pill-muted">Clean</span>`;
      const pinWarn = c.pinWarnings.length > 0 ? `<span class="pill pill-amber">Pin drift</span>` : '';
      const verText = isSel && bump !== 'Keep' ? `v${esc(c.localVersion)} → v${esc(targetVer)}` : `v${esc(c.localVersion)}`;

      return `
        <div class="rel-mod-row ${isSel ? 'selected' : ''} ${focused ? 'focused' : ''}" data-mod="${esc(c.name)}">
          <input type="checkbox" ${isSel ? 'checked' : ''} data-chk="${esc(c.name)}" />
          ${modIconHtml(c.name, c.hasIcon, 26)}
          <div>
            <div class="rel-mod-title">${esc(c.name)} <span class="mono muted small">${verText}</span></div>
            <div class="rel-mod-sub">${badge}${pinWarn}<span>TS: ${c.thunderstoreVersion ? 'v' + esc(c.thunderstoreVersion) : '—'}</span></div>
          </div>
          <select class="input input-sm" data-bump="${esc(c.name)}" ${isSel ? '' : 'disabled'}>
            ${['Keep', 'Patch', 'Minor', 'Major'].map(b => `<option value="${b}" ${bump === b ? 'selected' : ''}>${b}</option>`).join('')}
          </select>
        </div>`;
    }).join('');
  }

  function renderReleaseSummary() {
    const el = $('#rel-summary-pills');
    const selected = state.candidates.filter(c => state.releaseSelected.has(c.name));
    if (!selected.length) {
      el.innerHTML = `<span class="muted small">Check one or more mods on the left to include them in this release.</span>`;
      return;
    }
    el.innerHTML = selected.map(c => {
      const bump = state.releaseSelected.get(c.name);
      const next = nextVersionPreview(c.localVersion, bump);
      return `<span class="pill pill-gold mono">${esc(c.name)} ${esc(c.localVersion)} → ${esc(next)}</span>`;
    }).join('');
  }

  $('#release-mod-list').addEventListener('click', (e) => {
    if (e.target.matches('select[data-bump]')) return;
    if (e.target.matches('input[data-chk]')) {
      const name = e.target.dataset.chk;
      if (e.target.checked) state.releaseSelected.set(name, 'Patch');
      else state.releaseSelected.delete(name);
      state.releaseFocusMod = name;
      renderReleaseList();
      renderReleaseSummary();
      renderReleaseEditor(name);
      return;
    }
    const row = e.target.closest('.rel-mod-row');
    if (row) {
      state.releaseFocusMod = row.dataset.mod;
      renderReleaseList();
      renderReleaseEditor(row.dataset.mod);
    }
  });

  $('#release-mod-list').addEventListener('change', (e) => {
    if (e.target.matches('select[data-bump]')) {
      state.releaseSelected.set(e.target.dataset.bump, e.target.value);
      renderReleaseList();
      renderReleaseSummary();
    }
  });

  function setRelSaveStatus(text, kind = 'muted') {
    const el = $('#rel-save-status');
    if (!el) return;
    el.classList.remove('hidden', 'pill-muted', 'pill-amber', 'pill-green', 'pill-red');
    el.classList.add(`pill-${kind}`);
    el.textContent = text;
  }

  async function saveReleaseUnreleased(modName, text) {
    setRelSaveStatus('Saving…', 'amber');
    try {
      await api(`/api/release/${modName}/unreleased`, { method: 'PUT', body: JSON.stringify({ markdown: text }) });
      const c = state.candidates.find(x => x.name === modName);
      if (c) {
        c.unreleasedMarkdown = text;
        c.hasChangesSinceRelease = c.dirtyFiles > 0 || c.commitsSinceTag > 0 || text.trim().length > 0;
      }
      renderReleaseList();
      setRelSaveStatus('Saved ✓', 'green');
    } catch (err) {
      setRelSaveStatus('Save failed', 'red');
      toast(err.message, 'err');
    }
  }

  function renderReleaseEditor(modName) {
    const c = state.candidates.find(x => x.name === modName);
    if (!c) return;
    if (state.relSaveTimer) { clearTimeout(state.relSaveTimer); state.relSaveTimer = null; }
    state.relUnreleasedBaseline = c.unreleasedMarkdown || '';

    $('#rel-editor-title').textContent = `A. Prepare Release Notes — ${c.name} (v${c.localVersion})`;
    $('#rel-editor-meta').textContent = `Last tag: ${c.lastGitTag || 'none'} · ${c.commitsSinceTag} commit(s) since tag · ${c.dirtyFiles} dirty file(s)`;
    setRelSaveStatus('Saved', 'muted');
    const revBtn = $('#btn-rel-revert');
    revBtn.classList.remove('hidden');
    revBtn.disabled = true;

    const commitsHtml = c.recentCommits.length
      ? c.recentCommits.map(l => `<li>${esc(l)}</li>`).join('')
      : '<li class="muted">No commits listed.</li>';
    const filesHtml = c.changedFiles.length
      ? c.changedFiles.map(l => `<li>${esc(l)}</li>`).join('')
      : '<li class="muted">No changed files since last tag.</li>';

    $('#rel-editor-body').innerHTML = `
      <div class="rel-split">
        <div>
          <label class="small muted" style="display:block;margin-bottom:4px">changelogs/unreleased.md (auto-saves)</label>
          <textarea id="rel-unreleased-ta" class="code-editor" spellcheck="false" placeholder="### Added\n- Concise player-facing summary...">${esc(c.unreleasedMarkdown)}</textarea>
        </div>
        <div>
          <label class="small muted" style="display:block;margin-bottom:4px">Recent Commits &amp; Changed Files</label>
          <div class="commit-box">
            <strong>Commits</strong>
            <ul>${commitsHtml}</ul>
            <strong>Changed Files</strong>
            <ul>${filesHtml}</ul>
          </div>
        </div>
      </div>`;

    const ta = $('#rel-unreleased-ta');
    ta.addEventListener('input', () => {
      revBtn.disabled = ta.value === state.relUnreleasedBaseline;
      setRelSaveStatus('Saving…', 'amber');
      if (state.relSaveTimer) clearTimeout(state.relSaveTimer);
      state.relSaveTimer = setTimeout(() => {
        state.relSaveTimer = null;
        saveReleaseUnreleased(modName, ta.value);
      }, 450);
    });
  }

  $('#btn-rel-revert').addEventListener('click', () => {
    const mod = state.releaseFocusMod;
    const ta = $('#rel-unreleased-ta');
    if (!mod || !ta) return;
    if (state.relSaveTimer) { clearTimeout(state.relSaveTimer); state.relSaveTimer = null; }
    ta.value = state.relUnreleasedBaseline;
    $('#btn-rel-revert').disabled = true;
    saveReleaseUnreleased(mod, ta.value);
  });

  $('#btn-release-select-changed').addEventListener('click', () => {
    state.candidates.filter(c => c.hasChangesSinceRelease).forEach(c => {
      if (!state.releaseSelected.has(c.name)) state.releaseSelected.set(c.name, 'Patch');
    });
    renderReleaseList();
    renderReleaseSummary();
  });

  $('#btn-release-clear').addEventListener('click', () => {
    state.releaseSelected.clear();
    resetPipelineCards();
    $('#dryrun-results').classList.add('hidden');
    $('#rel-error-card').classList.add('hidden');
    renderReleaseList();
    renderReleaseSummary();
  });

  function resetPipelineCards() {
    $$('#rel-pipeline-steps .step-card').forEach(card => {
      card.classList.remove('running', 'passed', 'failed');
      const badge = card.querySelector('.step-state-badge');
      if (badge) badge.textContent = 'pending';
    });
  }

  function applyRunState(run) {
    if (!run || !run.steps) return;
    run.steps.forEach(s => {
      const card = document.querySelector(`#rel-pipeline-steps .step-card[data-step="${s.number}"]`);
      if (!card) return;
      card.classList.remove('running', 'passed', 'failed');
      if (s.state !== 'pending') card.classList.add(s.state);
      const badge = card.querySelector('.step-state-badge');
      if (badge) badge.textContent = s.state === 'passed' ? '✓ passed' : (s.state === 'failed' ? '✖ failed' : s.state);
      const det = $(`#step-detail-${s.number}`);
      if (det && s.detail) det.textContent = s.detail;
    });

    if (run.status === 'failed') {
      const errCard = $('#rel-error-card');
      errCard.classList.remove('hidden');
      const modSuffix = run.failedMod ? ` (${run.failedMod})` : '';
      $('#rel-error-title').textContent = `Stopped at Step ${run.failedStep || '?'}${modSuffix}`;
      const text = (run.errorSummary || []).join('\n') || 'Check the full console for details.';
      state.lastReleaseErrorText = `Step ${run.failedStep}${modSuffix}:\n${text}`;
      $('#rel-error-lines').textContent = text;
    } else if (run.status === 'succeeded') {
      $('#rel-error-card').classList.add('hidden');
    }
  }

  function buildReleasePayload() {
    const items = Array.from(state.releaseSelected.entries()).map(([name, bump]) => ({ name, bump }));
    return {
      items,
      updateDownstreamPins: $('#chk-update-pins').checked,
      commitMessage: ($('#rel-commit-msg').value || '').trim() || null
    };
  }

  $('#btn-rel-dryrun').addEventListener('click', async () => {
    try {
      const res = await api('/api/release/dry-run', { method: 'POST', body: JSON.stringify(buildReleasePayload()) });
      const box = $('#dryrun-results');
      box.classList.remove('hidden');
      const statusPill = res.canProceed ? `<span class="pill pill-green">Ready</span>` : `<span class="pill pill-red">Blocked</span>`;
      const checksHtml = res.checks.map(c => {
        const cls = c.level === 'error' ? 'pill-red' : (c.level === 'warn' ? 'pill-amber' : 'pill-green');
        return `<div class="dryrun-item"><span class="pill ${cls}">${esc(c.level.toUpperCase())}</span><strong>${esc(c.mod)}</strong><span>${esc(c.message)}</span></div>`;
      }).join('');
      box.innerHTML = `<div class="small"><strong>Dry-Run Pre-Flight</strong> ${statusPill}</div><div class="dryrun-list">${checksHtml}</div>`;

      const step1 = document.querySelector('#rel-pipeline-steps .step-card[data-step="1"]');
      if (step1) {
        step1.classList.remove('running', 'passed', 'failed');
        step1.classList.add(res.canProceed ? 'passed' : 'failed');
        step1.querySelector('.step-state-badge').textContent = res.canProceed ? '✓ ready' : '✖ blocked';
      }
      if (!res.canProceed) {
        const errs = res.checks.filter(c => c.level === 'error').map(c => `[${c.mod}] ${c.message}`);
        $('#rel-error-card').classList.remove('hidden');
        $('#rel-error-title').textContent = 'Pre-Flight Check Blocked';
        state.lastReleaseErrorText = errs.join('\n');
        $('#rel-error-lines').textContent = state.lastReleaseErrorText;
      } else {
        $('#rel-error-card').classList.add('hidden');
      }
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-rel-execute').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    const summary = payload.items.map(i => {
      const c = state.candidates.find(x => x.name === i.name);
      return `• ${i.name}: ${c?.localVersion ?? '?'} → ${nextVersionPreview(c?.localVersion, i.bump)}`;
    }).join('\n');
    if (!confirm(`Run full 5-step release for ${payload.items.length} mod(s)?\n\n${summary}\n\nPipeline halts immediately on the first error.`)) return;

    resetPipelineCards();
    $('#rel-error-card').classList.add('hidden');
    $('#dryrun-results').classList.add('hidden');

    try {
      const run = await api('/api/release/execute', { method: 'POST', body: JSON.stringify(payload) });
      applyRunState(run);
      if (run.jobId) {
        const job = await api(`/api/jobs/${run.jobId}`);
        attachJob(job, async () => {
          const finalRun = await api(`/api/release/run/${run.runId}`);
          applyRunState(finalRun);
          if (state.releaseRunPoll) { clearInterval(state.releaseRunPoll); state.releaseRunPoll = null; }
          loadReleaseCandidates();
        });
      }
      if (state.releaseRunPoll) clearInterval(state.releaseRunPoll);
      state.releaseRunPoll = setInterval(async () => {
        try {
          const cur = await api(`/api/release/run/${run.runId}`);
          applyRunState(cur);
          if (cur.status !== 'running') {
            clearInterval(state.releaseRunPoll);
            state.releaseRunPoll = null;
          }
        } catch {}
      }, 650);
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-rel-copy-err').addEventListener('click', () => {
    if (!state.lastReleaseErrorText) return;
    navigator.clipboard?.writeText(state.lastReleaseErrorText);
    toast('Copied focused error summary to clipboard', 'ok');
  });
  $('#btn-rel-open-console').addEventListener('click', () => setConsoleOpen(true));

  // --- TAB 3: CHANGELOGS ---
  async function loadChangelogs() {
    try {
      state.changelogs = await api('/api/changelogs');
      renderChangelogs();
    } catch (err) { toast(`Changelogs failed: ${err.message}`, 'err'); }
  }

  function renderChangelogs() {
    const modFilter = $('#cl-mod-filter').value;
    const rawQ = ($('#cl-search').value || '').trim();
    const q = rawQ.toLowerCase();
    let list = state.changelogs.filter(e => {
      if (modFilter && e.modName !== modFilter) return false;
      if (state.clMode === 'unreleased' && !e.isUnreleased) return false;
      if (q && !(e.markdown.toLowerCase().includes(q) || e.modName.toLowerCase().includes(q) || e.version.toLowerCase().includes(q))) return false;
      return true;
    });

    const container = $('#changelogs-container');
    if (!list.length) {
      container.innerHTML = `<div class="card"><p class="muted">No changelog entries match this filter.</p></div>`;
      return;
    }

    const renderCard = (e) => `
      <div class="card">
        <div class="cl-card-head">
          <strong>${esc(e.modName)}</strong>
          <span class="pill ${e.isUnreleased ? 'pill-gold' : 'pill-blue'} mono">${e.isUnreleased ? 'unreleased' : 'v' + esc(e.version)}</span>
          ${e.date ? `<span class="muted small mono">${esc(e.date)}</span>` : ''}
          <span class="muted small mono" style="margin-left:auto">${esc(e.filePath)}</span>
        </div>
        <div class="md-body">${window.renderMarkdown(e.markdown)}</div>
      </div>`;

    if (state.clMode === 'bymod') {
      const groups = new Map();
      list.forEach(e => {
        if (!groups.has(e.modName)) groups.set(e.modName, []);
        groups.get(e.modName).push(e);
      });
      container.innerHTML = Array.from(groups.entries())
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([mod, items]) => `<div class="cl-group-title">${esc(mod)}</div>${items.map(renderCard).join('')}`)
        .join('');
    } else {
      container.innerHTML = list.map(renderCard).join('');
    }

    if (rawQ) highlightMatches(container, rawQ);
  }

  $$('#cl-mode .seg').forEach(b => b.addEventListener('click', () => {
    $$('#cl-mode .seg').forEach(x => x.classList.toggle('active', x === b));
    state.clMode = b.dataset.mode;
    renderChangelogs();
  }));
  $('#cl-mod-filter').addEventListener('change', renderChangelogs);
  $('#cl-search').addEventListener('input', renderChangelogs);

  // --- TAB 4: CONFIGS (Roslyn Bidirectional) ---
  async function loadConfigs(modName) {
    state.cfgMod = modName;
    state.cfgSourceEdits.clear();
    state.cfgCfgEdits.clear();
    $('#btn-cfg-rebuild').classList.add('hidden');
    updateCfgSaveBar();

    try {
      const data = await api(`/api/configs/${encodeURIComponent(modName)}?profile=${encodeURIComponent(state.activeProfile)}`);
      state.cfgData = data;
      $('#cfg-mod-select').value = data.modName;
      $('#cfg-meta').textContent = `${data.sourceFiles.length} C# file(s) · Profile: ${data.profile} (${data.cfgExists ? '.cfg found' : 'no .cfg in profile'})`;
      $('#cfg-stats').textContent = `${data.totalEntries} settings · ${data.diffCount} diff(s)`;
      renderConfigSections();
    } catch (err) {
      $('#cfg-sections-container').innerHTML = `<div class="card"><p class="muted">${esc(err.message)}</p></div>`;
    }
  }

  function updateCfgSaveBar() {
    const count = state.cfgSourceEdits.size + state.cfgCfgEdits.size;
    const saveBtn = $('#btn-cfg-save');
    saveBtn.disabled = count === 0;
    saveBtn.textContent = `Save Pending Changes (${count})`;
    $('#btn-cfg-discard').classList.toggle('hidden', count === 0);
  }

  function findCfgEntry(sec, key) {
    return state.cfgData?.sections.find(s => s.name === sec)?.entries.find(x => x.key === key);
  }

  function setCfgEdit(side, entry, newValue) {
    const k = keyOf(entry.section, entry.key);
    const baseline = side === 'src' ? (entry.sourceValue ?? '') : (entry.cfgValue ?? '');
    const map = side === 'src' ? state.cfgSourceEdits : state.cfgCfgEdits;
    if (valuesEqual(newValue, baseline, entry.valueType)) {
      map.delete(k);
    } else {
      map.set(k, String(newValue));
    }
    updateCfgSaveBar();
  }

  function effectiveVal(side, entry) {
    const k = keyOf(entry.section, entry.key);
    if (side === 'src') return state.cfgSourceEdits.has(k) ? state.cfgSourceEdits.get(k) : (entry.sourceValue ?? '');
    return state.cfgCfgEdits.has(k) ? state.cfgCfgEdits.get(k) : (entry.cfgValue ?? '');
  }

  function renderInput(side, entry) {
    const k = keyOf(entry.section, entry.key);
    const val = effectiveVal(side, entry);
    const disabled = (side === 'src' && (!entry.hasSource || !entry.sourceEditable)) || (side === 'cfg' && !entry.hasCfg);
    const disAttr = disabled ? 'disabled' : '';
    const dataAttr = `data-side="${side}" data-sec="${esc(entry.section)}" data-key="${esc(entry.key)}"`;
    const isDirty = side === 'src' ? state.cfgSourceEdits.has(k) : state.cfgCfgEdits.has(k);
    const baseline = side === 'src' ? (entry.sourceValue ?? '') : (entry.cfgValue ?? '');

    if (side === 'src' && !entry.hasSource) return `<span class="muted small">No C# binding</span>`;
    if (side === 'cfg' && !entry.hasCfg) return `<span class="muted small">Missing in .cfg</span>`;

    let control;
    if (entry.valueType === 'Boolean') {
      const bVal = String(val).toLowerCase() === 'true';
      control = `<select class="input input-sm" ${dataAttr} ${disAttr}>
        <option value="true" ${bVal ? 'selected' : ''}>true</option>
        <option value="false" ${!bVal ? 'selected' : ''}>false</option>
      </select>`;
    } else if (entry.acceptableValues && entry.acceptableValues.length > 0) {
      control = `<select class="input input-sm" ${dataAttr} ${disAttr}>
        ${entry.acceptableValues.map(av => `<option value="${esc(av)}" ${String(av).toLowerCase() === String(val).toLowerCase() ? 'selected' : ''}>${esc(av)}</option>`).join('')}
      </select>`;
    } else if (entry.valueType === 'Int32' || entry.valueType === 'Single' || entry.valueType === 'Double') {
      const step = entry.valueType === 'Int32' ? '1' : 'any';
      const minA = entry.min != null ? `min="${entry.min}"` : '';
      const maxA = entry.max != null ? `max="${entry.max}"` : '';
      const rangeHint = (entry.min != null || entry.max != null) ? `<span class="cfg-range">range: ${entry.min ?? '−∞'} .. ${entry.max ?? '+∞'}</span>` : '';
      control = `<input type="number" class="input input-sm mono" step="${step}" ${minA} ${maxA} value="${esc(val)}" ${dataAttr} ${disAttr} />${rangeHint}`;
    } else {
      control = `<input type="text" class="input input-sm mono" value="${esc(val)}" ${dataAttr} ${disAttr} />`;
    }

    return isDirty ? `${control}<span class="cfg-was">was: ${esc(baseline)}</span>` : control;
  }

  function renderConfigSections() {
    if (!state.cfgData) return;
    const diffsOnly = $('#cfg-diffs-only').checked;
    const q = ($('#cfg-search').value || '').toLowerCase().trim();

    const html = state.cfgData.sections.map(sec => {
      const entries = sec.entries.filter(e => {
        if (diffsOnly) {
          const k = keyOf(e.section, e.key);
          const sv = effectiveVal('src', e);
          const cv = effectiveVal('cfg', e);
          const dirty = state.cfgSourceEdits.has(k) || state.cfgCfgEdits.has(k);
          const liveDiff = e.hasSource && e.hasCfg && !valuesEqual(sv, cv, e.valueType);
          if (!e.isDiff && !dirty && !liveDiff) return false;
        }
        if (q) {
          const hay = `${e.section} ${e.key} ${e.description || ''}`.toLowerCase();
          if (!hay.includes(q)) return false;
        }
        return true;
      });
      if (!entries.length) return '';

      const collapsed = state.cfgCollapsed.has(sec.name);
      const rowsHtml = entries.map(e => {
        const k = keyOf(e.section, e.key);
        const srcDirty = state.cfgSourceEdits.has(k);
        const cfgDirty = state.cfgCfgEdits.has(k);
        const dirty = srcDirty || cfgDirty;
        const srcDisabled = !e.hasSource || !e.sourceEditable || !e.hasCfg;
        const cfgDisabled = !e.hasSource || !e.hasCfg;
        return `
          <div class="cfg-row ${dirty ? 'is-dirty' : ''}">
            <div>
              <div class="cfg-key">${esc(e.key)} ${e.isAdminOnly ? '<span class="pill pill-muted">server</span>' : ''} ${!e.sourceEditable && e.hasSource ? '<span class="pill pill-amber">expr</span>' : ''}</div>
              ${e.description ? `<div class="cfg-desc">${esc(e.description)}</div>` : ''}
            </div>
            <div class="cfg-input-wrap ${srcDirty ? 'cell-dirty' : ''}">${renderInput('src', e)}</div>
            <div class="cfg-sync-btns">
              <button class="btn btn-sm" title="Copy live .cfg -> C# default" data-cfg-sync="pull" data-sec="${esc(e.section)}" data-key="${esc(e.key)}" ${srcDisabled ? 'disabled' : ''}>←</button>
              <button class="btn btn-sm" title="Copy C# default -> live .cfg" data-cfg-sync="push" data-sec="${esc(e.section)}" data-key="${esc(e.key)}" ${cfgDisabled ? 'disabled' : ''}>→</button>
            </div>
            <div class="cfg-input-wrap ${cfgDirty ? 'cell-dirty' : ''}">${renderInput('cfg', e)}</div>
          </div>`;
      }).join('');

      return `
        <div class="cfg-section">
          <div class="cfg-section-head" data-sec-toggle="${esc(sec.name)}">
            <div class="cfg-section-title">
              <span>${collapsed ? '▸' : '▾'}</span>
              <span>[${esc(sec.name)}]</span>
              ${sec.diffCount ? `<span class="pill pill-muted">${sec.diffCount} diff</span>` : `<span class="pill pill-green">synced</span>`}
            </div>
            <div class="cfg-section-actions">
              <button class="btn btn-sm" data-sec-sync="pull" data-sec="${esc(sec.name)}">← Pull Section</button>
              <button class="btn btn-sm" data-sec-sync="push" data-sec="${esc(sec.name)}">→ Push Section</button>
            </div>
          </div>
          ${collapsed ? '' : `<div class="cfg-grid-head"><span>Setting</span><span>C# Source Default</span><span style="text-align:center">Sync</span><span>Live Gale .cfg</span></div>${rowsHtml}`}
        </div>`;
    }).join('');

    $('#cfg-sections-container').innerHTML = html || `<div class="card"><p class="muted">No settings match the current filter.</p></div>`;
  }

  $('#cfg-mod-select').addEventListener('change', (e) => loadConfigs(e.target.value));
  $('#cfg-diffs-only').addEventListener('change', renderConfigSections);
  $('#cfg-search').addEventListener('input', renderConfigSections);

  $('#cfg-sections-container').addEventListener('change', (e) => {
    const el = e.target;
    if (!el.dataset.side) return;
    const entry = findCfgEntry(el.dataset.sec, el.dataset.key);
    if (!entry) return;
    setCfgEdit(el.dataset.side, entry, el.value);
    renderConfigSections();
  });

  $('#cfg-sections-container').addEventListener('click', (e) => {
    const syncBtn = e.target.closest('button[data-cfg-sync]');
    if (syncBtn) {
      const entry = findCfgEntry(syncBtn.dataset.sec, syncBtn.dataset.key);
      if (!entry) return;
      if (syncBtn.dataset.cfgSync === 'pull') setCfgEdit('src', entry, effectiveVal('cfg', entry));
      else setCfgEdit('cfg', entry, effectiveVal('src', entry));
      renderConfigSections();
      return;
    }

    const secBtn = e.target.closest('button[data-sec-sync]');
    if (secBtn) {
      e.stopPropagation();
      const section = state.cfgData.sections.find(s => s.name === secBtn.dataset.sec);
      if (!section) return;
      section.entries.forEach(entry => {
        if (!entry.hasSource || !entry.hasCfg) return;
        if (secBtn.dataset.secSync === 'pull' && entry.sourceEditable) setCfgEdit('src', entry, effectiveVal('cfg', entry));
        if (secBtn.dataset.secSync === 'push') setCfgEdit('cfg', entry, effectiveVal('src', entry));
      });
      renderConfigSections();
      return;
    }

    const head = e.target.closest('.cfg-section-head');
    if (head) {
      const sec = head.dataset.secToggle;
      if (state.cfgCollapsed.has(sec)) state.cfgCollapsed.delete(sec);
      else state.cfgCollapsed.add(sec);
      renderConfigSections();
    }
  });

  $('#btn-cfg-pull-mod').addEventListener('click', () => {
    state.cfgData?.sections.forEach(s => s.entries.forEach(entry => {
      if (entry.hasSource && entry.sourceEditable && entry.hasCfg) setCfgEdit('src', entry, effectiveVal('cfg', entry));
    }));
    renderConfigSections();
  });
  $('#btn-cfg-push-mod').addEventListener('click', () => {
    state.cfgData?.sections.forEach(s => s.entries.forEach(entry => {
      if (entry.hasSource && entry.hasCfg) setCfgEdit('cfg', entry, effectiveVal('src', entry));
    }));
    renderConfigSections();
  });
  $('#btn-cfg-discard').addEventListener('click', () => {
    state.cfgSourceEdits.clear();
    state.cfgCfgEdits.clear();
    updateCfgSaveBar();
    renderConfigSections();
  });

  $('#btn-cfg-save').addEventListener('click', async () => {
    const parseMap = (m) => Array.from(m.entries()).map(([k, value]) => {
      const [section, key] = k.split('\u001F');
      return { section, key, value: String(value) };
    });
    try {
      const res = await api(`/api/configs/${encodeURIComponent(state.cfgMod)}/save`, {
        method: 'POST',
        body: JSON.stringify({ profile: state.activeProfile, sourceEdits: parseMap(state.cfgSourceEdits), cfgEdits: parseMap(state.cfgCfgEdits) })
      });
      toast(res.errors?.length ? `Saved with errors: ${res.errors.join('; ')}` : `Saved ${res.sourceUpdated} C# default(s) and ${res.cfgUpdated} .cfg value(s)`, res.errors?.length ? 'err' : 'ok');
      const hadSource = res.sourceUpdated > 0;
      await loadConfigs(state.cfgMod);
      if (hadSource) $('#btn-cfg-rebuild').classList.remove('hidden');
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-cfg-rebuild').addEventListener('click', async () => {
    try { attachJob(await api(`/api/mods/${state.cfgMod}/build?rebuild=false&withDependents=false&profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' })); }
    catch (err) { toast(err.message, 'err'); }
  });

  // --- TAB 5: DUAL-PANE DRAG-AND-DROP ROADMAP & BACKLOG CARDS ---
  let cardSeq = 1;
  function parseCards(md) {
    const lines = String(md || '').replace(/\r\n/g, '\n').split('\n');
    const preambleLines = [];
    const cards = [];
    let cur = null;

    for (const line of lines) {
      if (line.startsWith('## ')) {
        if (cur) cards.push({ id: `c${cardSeq++}`, title: cur.title, body: cur.body.join('\n').trim() });
        cur = { title: line.slice(3).trim(), body: [] };
      } else if (cur) {
        cur.body.push(line);
      } else {
        preambleLines.push(line);
      }
    }
    if (cur) cards.push({ id: `c${cardSeq++}`, title: cur.title, body: cur.body.join('\n').trim() });
    return { preamble: preambleLines.join('\n').trim(), cards };
  }

  function serializeCards(preamble, cards) {
    const parts = [];
    if (preamble && preamble.trim()) parts.push(preamble.trim());
    cards.forEach(c => {
      const title = (c.title || 'Untitled').trim();
      const body = (c.body || '').trim();
      parts.push(body ? `## ${title}\n${body}` : `## ${title}`);
    });
    return parts.length ? parts.join('\n\n') + '\n' : '';
  }

  function syncEditorFromCards(pane) {
    const ta = pane === 'rm' ? $('#rm-editor') : $('#bl-editor');
    const preamble = pane === 'rm' ? state.rmPreamble : state.blPreamble;
    const cards = pane === 'rm' ? state.rmCards : state.blCards;
    ta.value = serializeCards(preamble, cards);
  }

  function syncCardsFromEditor(pane) {
    const ta = pane === 'rm' ? $('#rm-editor') : $('#bl-editor');
    const parsed = parseCards(ta.value);
    if (pane === 'rm') { state.rmPreamble = parsed.preamble; state.rmCards = parsed.cards; }
    else { state.blPreamble = parsed.preamble; state.blCards = parsed.cards; }
  }

  function setPlanSaveStatus(text, kind = 'muted') {
    const el = $('#plan-save-status');
    if (!el) return;
    el.classList.remove('pill-muted', 'pill-amber', 'pill-green', 'pill-red');
    el.classList.add(`pill-${kind}`);
    el.textContent = text;
  }

  function snapshotPlanning() {
    return {
      rm: $('#rm-editor').value,
      bl: $('#bl-editor').value
    };
  }

  function updatePlanningDirtyUi() {
    const cur = snapshotPlanning();
    const differsFromBaseline = cur.rm !== state.planBaseline.rm || cur.bl !== state.planBaseline.bl;
    $('#btn-plan-undo').disabled = state.planHistoryIdx <= 0;
    $('#btn-plan-redo').disabled = state.planHistoryIdx >= state.planHistory.length - 1;
    $('#btn-plan-revert').disabled = !differsFromBaseline;
  }

  function pushPlanHistory() {
    const snap = snapshotPlanning();
    const prev = state.planHistory[state.planHistoryIdx];
    if (prev && prev.rm === snap.rm && prev.bl === snap.bl) {
      updatePlanningDirtyUi();
      return;
    }
    if (state.planHistoryIdx < state.planHistory.length - 1) {
      state.planHistory = state.planHistory.slice(0, state.planHistoryIdx + 1);
    }
    state.planHistory.push(snap);
    if (state.planHistory.length > 50) {
      state.planHistory.shift();
    }
    state.planHistoryIdx = state.planHistory.length - 1;
    updatePlanningDirtyUi();
  }

  function applyPlanSnapshot(snap, saveNow = true) {
    $('#rm-editor').value = snap.rm;
    $('#bl-editor').value = snap.bl;
    state.editingCard = null;
    syncCardsFromEditor('rm');
    syncCardsFromEditor('bl');
    renderCardsPane('rm');
    renderCardsPane('bl');
    updatePlanningDirtyUi();
    if (saveNow) {
      autoSavePlanning(true, true, true);
    }
  }

  function autoSavePlanning(saveRm, saveBl, immediate = false) {
    if (!state.planningId) return;
    setPlanSaveStatus('Saving…', 'amber');

    const runSave = async (doRm, doBl) => {
      try {
        const req = {
          roadmapMarkdown: doRm ? $('#rm-editor').value : null,
          backlogMarkdown: doBl ? $('#bl-editor').value : null
        };
        const pair = await api(`/api/planning/${encodeURIComponent(state.planningId)}`, { method: 'PUT', body: JSON.stringify(req) });
        state.planningPair = pair;
        if (doRm) $('#rm-missing-pill').classList.toggle('hidden', pair.roadmapExists);
        if (doBl) $('#bl-missing-pill').classList.toggle('hidden', pair.backlogExists);
        setPlanSaveStatus('Saved ✓', 'green');
        updatePlanningDirtyUi();
      } catch (err) {
        setPlanSaveStatus('Save failed', 'red');
        toast(err.message, 'err');
      }
    };

    if (immediate) {
      if (saveRm && state.planSaveTimers.rm) { clearTimeout(state.planSaveTimers.rm); state.planSaveTimers.rm = null; }
      if (saveBl && state.planSaveTimers.bl) { clearTimeout(state.planSaveTimers.bl); state.planSaveTimers.bl = null; }
      runSave(saveRm, saveBl);
      return;
    }

    if (saveRm) {
      if (state.planSaveTimers.rm) clearTimeout(state.planSaveTimers.rm);
      state.planSaveTimers.rm = setTimeout(() => { state.planSaveTimers.rm = null; runSave(true, false); }, 450);
    }
    if (saveBl) {
      if (state.planSaveTimers.bl) clearTimeout(state.planSaveTimers.bl);
      state.planSaveTimers.bl = setTimeout(() => { state.planSaveTimers.bl = null; runSave(false, true); }, 450);
    }
  }

  function renderCardsPane(pane) {
    const container = pane === 'rm' ? $('#rm-cards') : $('#bl-cards');
    const preamble = pane === 'rm' ? state.rmPreamble : state.blPreamble;
    const cards = pane === 'rm' ? state.rmCards : state.blCards;
    const moveArrow = pane === 'rm' ? '→' : '←';
    const moveTitle = pane === 'rm' ? 'Move to Backlog' : 'Move to Roadmap';

    let html = '';
    if (preamble) {
      html += `<div class="plan-preamble md-body">${window.renderMarkdown(preamble)}</div>`;
    }
    if (!cards.length) {
      html += `<div class="plan-empty">No cards yet. Drag a card here or click <strong>+ Add Item</strong>.</div>`;
    } else {
      html += cards.map(c => {
        if (state.editingCard && state.editingCard.pane === pane && state.editingCard.id === c.id) {
          return `
            <div class="plan-card" data-pane="${pane}" data-card-id="${c.id}">
              <div class="plan-card-editor">
                <input type="text" class="input input-sm" data-edit-title value="${esc(c.title)}" placeholder="Card title" />
                <textarea class="code-editor" data-edit-body spellcheck="false" placeholder="- Details…">${esc(c.body)}</textarea>
                <div class="toolbar">
                  <button class="btn btn-sm btn-gold" data-card-act="save-edit" data-pane="${pane}" data-card-id="${c.id}">Done</button>
                  <button class="btn btn-sm btn-ghost" data-card-act="cancel-edit">Cancel</button>
                </div>
              </div>
            </div>`;
        }
        return `
          <div class="plan-card" draggable="true" data-pane="${pane}" data-card-id="${c.id}">
            <div class="plan-card-head">
              <div class="plan-card-title-wrap">
                <span class="drag-handle" title="Drag to move or reorder">⋮⋮</span>
                <span class="plan-card-title">${esc(c.title)}</span>
              </div>
              <div class="plan-card-actions">
                <button class="btn btn-sm btn-ghost" title="Edit card" data-card-act="edit" data-pane="${pane}" data-card-id="${c.id}">Edit</button>
                <button class="btn btn-sm btn-ghost" title="${moveTitle}" data-card-act="move" data-pane="${pane}" data-card-id="${c.id}">${moveArrow}</button>
                <button class="btn btn-sm btn-ghost" title="Delete card" data-card-act="delete" data-pane="${pane}" data-card-id="${c.id}">×</button>
              </div>
            </div>
            ${c.body ? `<div class="plan-card-body md-body">${window.renderMarkdown(c.body)}</div>` : ''}
          </div>`;
      }).join('');
    }
    container.innerHTML = html;
  }

  async function loadPlanningTargets(selectId) {
    try {
      state.planningTargets = await api('/api/planning');
      const sel = $('#rm-select');
      const studio = state.planningTargets.filter(i => i.group === 'Studio');
      const mods = state.planningTargets.filter(i => i.group === 'Mod');
      sel.innerHTML = `<optgroup label="Studio">${studio.map(i => `<option value="${esc(i.id)}">${esc(i.label)}</option>`).join('')}</optgroup>`
        + `<optgroup label="Mods">${mods.map(i => `<option value="${esc(i.id)}">${esc(i.label)}${i.hasRoadmap || i.hasBacklog ? '' : ' (empty)'}</option>`).join('')}</optgroup>`;
      const target = selectId || state.planningId;
      sel.value = target;
      await loadPlanningPair(target);
    } catch (err) { toast(err.message, 'err'); }
  }

  async function loadPlanningPair(id) {
    state.planningId = id;
    const pair = await api(`/api/planning/${encodeURIComponent(id)}`);
    state.planningPair = pair;
    state.rmDirty = false;
    state.blDirty = false;
    state.editingCard = null;
    updatePlanningDirtyUi();

    $('#rm-icon-slot').innerHTML = id === 'studio' ? '' : modIconHtml(pair.label, pair.hasIcon, 22);
    $('#rm-path').textContent = pair.roadmapPath;
    $('#bl-path').textContent = pair.backlogPath;
    $('#rm-missing-pill').classList.toggle('hidden', pair.roadmapExists);
    $('#bl-missing-pill').classList.toggle('hidden', pair.backlogExists);
    $('#rm-editor').value = pair.roadmapMarkdown;
    $('#bl-editor').value = pair.backlogMarkdown;
    state.planBaseline = { rm: pair.roadmapMarkdown, bl: pair.backlogMarkdown };
    state.planHistory = [{ rm: pair.roadmapMarkdown, bl: pair.backlogMarkdown }];
    state.planHistoryIdx = 0;
    setPlanSaveStatus('Saved', 'muted');
    syncCardsFromEditor('rm');
    syncCardsFromEditor('bl');
    renderCardsPane('rm');
    renderCardsPane('bl');
    updatePlanningDirtyUi();
  }

  function setPaneMode(pane, mode) {
    const isRm = pane === 'rm';
    if (isRm) {
      state.rmMode = mode;
      $$('#rm-mode .seg').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
      $('#rm-cards').classList.toggle('hidden', mode !== 'cards');
      $('#rm-editor').classList.toggle('hidden', mode !== 'raw');
    } else {
      state.blMode = mode;
      $$('#bl-mode .seg').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
      $('#bl-cards').classList.toggle('hidden', mode !== 'cards');
      $('#bl-editor').classList.toggle('hidden', mode !== 'raw');
    }
    if (mode === 'cards') { syncCardsFromEditor(pane); renderCardsPane(pane); }
    else { syncEditorFromCards(pane); }
  }

  function moveCard(srcPane, cardId, dstPane, insertBeforeId = null) {
    const srcList = srcPane === 'rm' ? state.rmCards : state.blCards;
    const dstList = dstPane === 'rm' ? state.rmCards : state.blCards;
    const idx = srcList.findIndex(c => c.id === cardId);
    if (idx === -1) return;
    const [card] = srcList.splice(idx, 1);

    let insertIdx = dstList.length;
    if (insertBeforeId) {
      const targetIdx = dstList.findIndex(c => c.id === insertBeforeId);
      if (targetIdx !== -1) insertIdx = targetIdx;
    }
    dstList.splice(insertIdx, 0, card);

    syncEditorFromCards(srcPane);
    syncEditorFromCards(dstPane);
    pushPlanHistory();
    renderCardsPane('rm');
    renderCardsPane('bl');
    autoSavePlanning(srcPane === 'rm' || dstPane === 'rm', srcPane === 'bl' || dstPane === 'bl', true);
  }

  function bindPlanningPane(pane) {
    const zone = pane === 'rm' ? $('#rm-cards') : $('#bl-cards');

    zone.addEventListener('click', (e) => {
      const btn = e.target.closest('button[data-card-act]');
      if (!btn) return;
      const act = btn.dataset.cardAct;
      const cid = btn.dataset.cardId;
      const list = pane === 'rm' ? state.rmCards : state.blCards;

      if (act === 'edit') {
        state.editingCard = { pane, id: cid };
        renderCardsPane(pane);
      } else if (act === 'cancel-edit') {
        state.editingCard = null;
        renderCardsPane(pane);
      } else if (act === 'save-edit') {
        const cardEl = btn.closest('.plan-card');
        const c = list.find(x => x.id === cid);
        if (c && cardEl) {
          c.title = cardEl.querySelector('[data-edit-title]').value.trim() || 'Untitled';
          c.body = cardEl.querySelector('[data-edit-body]').value.trim();
          syncEditorFromCards(pane);
          pushPlanHistory();
          autoSavePlanning(pane === 'rm', pane === 'bl', true);
        }
        state.editingCard = null;
        renderCardsPane(pane);
      } else if (act === 'move') {
        moveCard(pane, cid, pane === 'rm' ? 'bl' : 'rm');
      } else if (act === 'delete') {
        const idx = list.findIndex(x => x.id === cid);
        if (idx !== -1) {
          list.splice(idx, 1);
          syncEditorFromCards(pane);
          pushPlanHistory();
          renderCardsPane(pane);
          autoSavePlanning(pane === 'rm', pane === 'bl', true);
        }
      }
    });

    zone.addEventListener('dragstart', (e) => {
      const cardEl = e.target.closest('.plan-card[draggable="true"]');
      if (!cardEl) return;
      state.dragCard = { pane, id: cardEl.dataset.cardId };
      cardEl.classList.add('dragging');
      e.dataTransfer.effectAllowed = 'move';
      e.dataTransfer.setData('text/plain', cardEl.dataset.cardId);
    });

    zone.addEventListener('dragend', () => {
      state.dragCard = null;
      $$('.plan-card.dragging, .plan-card.drop-before').forEach(el => el.classList.remove('dragging', 'drop-before'));
      $$('.cards-dropzone.drag-over').forEach(el => el.classList.remove('drag-over'));
    });

    zone.addEventListener('dragover', (e) => {
      if (!state.dragCard) return;
      e.preventDefault();
      zone.classList.add('drag-over');
      $$('.plan-card.drop-before').forEach(el => el.classList.remove('drop-before'));
      const overCard = e.target.closest('.plan-card[draggable="true"]');
      if (overCard && overCard.dataset.cardId !== state.dragCard.id) {
        overCard.classList.add('drop-before');
      }
    });

    zone.addEventListener('dragleave', (e) => {
      if (!zone.contains(e.relatedTarget)) zone.classList.remove('drag-over');
    });

    zone.addEventListener('drop', (e) => {
      if (!state.dragCard) return;
      e.preventDefault();
      zone.classList.remove('drag-over');
      const overCard = e.target.closest('.plan-card[draggable="true"]');
      const beforeId = (overCard && overCard.dataset.cardId !== state.dragCard.id) ? overCard.dataset.cardId : null;
      moveCard(state.dragCard.pane, state.dragCard.id, pane, beforeId);
      state.dragCard = null;
    });
  }

  function addNewCard(pane) {
    const list = pane === 'rm' ? state.rmCards : state.blCards;
    const newCard = { id: `c${cardSeq++}`, title: 'New Item', body: '- ' };
    list.unshift(newCard);
    state.editingCard = { pane, id: newCard.id };
    if (pane === 'rm' && state.rmMode !== 'cards') setPaneMode('rm', 'cards');
    if (pane === 'bl' && state.blMode !== 'cards') setPaneMode('bl', 'cards');
    syncEditorFromCards(pane);
    pushPlanHistory();
    renderCardsPane(pane);
    autoSavePlanning(pane === 'rm', pane === 'bl', true);
  }

  function undoPlan() {
    if (state.planHistoryIdx <= 0) return;
    state.planHistoryIdx--;
    applyPlanSnapshot(state.planHistory[state.planHistoryIdx], true);
  }

  function redoPlan() {
    if (state.planHistoryIdx >= state.planHistory.length - 1) return;
    state.planHistoryIdx++;
    applyPlanSnapshot(state.planHistory[state.planHistoryIdx], true);
  }

  bindPlanningPane('rm');
  bindPlanningPane('bl');
  $('#rm-select').addEventListener('change', (e) => loadPlanningPair(e.target.value));
  $$('#rm-mode .seg').forEach(b => b.addEventListener('click', () => setPaneMode('rm', b.dataset.mode)));
  $$('#bl-mode .seg').forEach(b => b.addEventListener('click', () => setPaneMode('bl', b.dataset.mode)));
  $('#rm-editor').addEventListener('input', () => { pushPlanHistory(); autoSavePlanning(true, false, false); });
  $('#bl-editor').addEventListener('input', () => { pushPlanHistory(); autoSavePlanning(false, true, false); });
  $('#btn-rm-add').addEventListener('click', () => addNewCard('rm'));
  $('#btn-bl-add').addEventListener('click', () => addNewCard('bl'));
  $('#btn-plan-undo').addEventListener('click', undoPlan);
  $('#btn-plan-redo').addEventListener('click', redoPlan);
  $('#btn-plan-revert').addEventListener('click', () => {
    $('#rm-editor').value = state.planBaseline.rm;
    $('#bl-editor').value = state.planBaseline.bl;
    pushPlanHistory();
    applyPlanSnapshot(state.planBaseline, true);
    toast('Reverted Roadmap & Backlog to loaded snapshot', 'ok');
  });

  document.addEventListener('keydown', (e) => {
    if (state.activeTab !== 'roadmaps') return;
    const tag = (document.activeElement?.tagName || '').toLowerCase();
    if (tag === 'input' || tag === 'textarea') return;
    if ((e.ctrlKey || e.metaKey) && !e.shiftKey && e.key.toLowerCase() === 'z') {
      e.preventDefault();
      undoPlan();
    } else if ((e.ctrlKey || e.metaKey) && (e.key.toLowerCase() === 'y' || (e.shiftKey && e.key.toLowerCase() === 'z'))) {
      e.preventDefault();
      redoPlan();
    }
  });

  // --- TAB 6: TOOLS ---
  async function loadTools() {
    try {
      state.tools = await api('/api/tools');
      const sel = $('#tools-mod-filter');
      if (sel.options.length === 0) {
        const mods = Array.from(new Set(state.tools.flatMap(t => t.relatedMods || []))).filter(m => m.toLowerCase() !== 'all mods').sort();
        sel.innerHTML = `<option value="">All mods</option>` + mods.map(m => `<option value="${esc(m)}">${esc(m)}</option>`).join('');
      }
      renderTools();
    } catch (err) { toast(err.message, 'err'); }
  }

  function renderTools() {
    const modF = $('#tools-mod-filter').value;
    const q = ($('#tools-search').value || '').toLowerCase().trim();
    const list = state.tools.filter(t => {
      if (modF && !(t.relatedMods || []).includes(modF)) return false;
      if (q && !(t.name.toLowerCase().includes(q) || t.description.toLowerCase().includes(q))) return false;
      return true;
    });
    $('#tools-grid').innerHTML = list.map(t => `
      <div class="card tool-card">
        <div class="tool-card-head">
          <h3>${esc(t.name)}</h3>
          <span class="pill ${t.hasOutput ? 'pill-green' : 'pill-muted'}">${t.hasOutput ? 'Ready' : 'Run to generate'}</span>
        </div>
        <div class="tool-tags">${(t.relatedMods || []).map(m => `<span class="pill pill-blue">${esc(m)}</span>`).join('')}</div>
        <p class="muted small">${esc(t.description)}</p>
        <div class="small mono muted">${esc(t.outputSummary || '')}${t.lastGeneratedUtc ? ` · ${fmtDate(t.lastGeneratedUtc)}` : ''}</div>
        <div class="tool-card-footer">
          <button class="btn btn-gold" data-tool-run="${esc(t.id)}">${esc(t.actionLabel)}</button>
          ${t.openUrl && t.hasOutput ? `<a class="btn" href="${esc(t.openUrl)}" target="_blank" rel="noopener">Open in New Tab ↗</a>` : ''}
        </div>
      </div>`).join('') || `<div class="card"><p class="muted">No tools match the current filter.</p></div>`;
  }

  $('#tools-mod-filter').addEventListener('change', renderTools);
  $('#tools-search').addEventListener('input', renderTools);
  $('#btn-tools-refresh').addEventListener('click', loadTools);
  $('#tools-grid').addEventListener('click', async (e) => {
    const btn = e.target.closest('button[data-tool-run]');
    if (!btn) return;
    try { attachJob(await api(`/api/tools/${btn.dataset.toolRun}/run?profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' })); }
    catch (err) { toast(err.message, 'err'); }
  });

  // Initial load
  loadOverview(false);
})();
