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
    releaseDoneSteps: new Set(),
    // Changelogs
    changelogs: [],
    clMode: 'chronological',
    // Configs
    cfgMod: 'VikingWeapons',
    cfgData: null,
    cfgSourceEdits: new Map(), // key -> newValue
    cfgCfgEdits: new Map(),    // key -> newValue
    cfgCollapsed: new Set(),
    // Planning (dual pane)
    planningTargets: [],
    planningId: 'studio',
    planningPair: null,
    rmMode: 'preview',
    blMode: 'preview',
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

  function renderReleaseEditor(modName) {
    const c = state.candidates.find(x => x.name === modName);
    if (!c) return;
    $('#rel-editor-title').textContent = `A. Prepare Release Notes — ${c.name} (v${c.localVersion})`;
    $('#rel-editor-meta').textContent = `Last tag: ${c.lastGitTag || 'none'} · ${c.commitsSinceTag} commit(s) since tag · ${c.dirtyFiles} dirty file(s)`;
    $('#btn-save-unreleased').classList.remove('hidden');

    const commitsHtml = c.recentCommits.length
      ? c.recentCommits.map(l => `<li>${esc(l)}</li>`).join('')
      : '<li class="muted">No commits listed.</li>';
    const filesHtml = c.changedFiles.length
      ? c.changedFiles.map(l => `<li>${esc(l)}</li>`).join('')
      : '<li class="muted">No changed files since last tag.</li>';

    $('#rel-editor-body').innerHTML = `
      <div class="rel-split">
        <div>
          <label class="small muted" style="display:block;margin-bottom:4px">changelogs/unreleased.md</label>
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
  }

  $('#btn-save-unreleased').addEventListener('click', async () => {
    const mod = state.releaseFocusMod;
    const ta = $('#rel-unreleased-ta');
    if (!mod || !ta) return;
    try {
      await api(`/api/release/${mod}/unreleased`, { method: 'PUT', body: JSON.stringify({ markdown: ta.value }) });
      toast(`Saved changelogs/unreleased.md for ${mod}`, 'ok');
      loadReleaseCandidates();
    } catch (err) { toast(err.message, 'err'); }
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
    state.releaseDoneSteps.clear();
    $$('.step-card').forEach(b => b.classList.remove('completed'));
    $$('.step-done').forEach(s => s.textContent = '');
    $('#dryrun-results').classList.add('hidden');
    renderReleaseList();
    renderReleaseSummary();
  });

  function markStepDone(id) {
    state.releaseDoneSteps.add(id);
    const btn = $(`#btn-step-${id}`);
    const span = $(`#done-${id}`);
    if (btn) btn.classList.add('completed');
    if (span) span.textContent = '✓';
  }

  function buildReleasePayload() {
    const items = Array.from(state.releaseSelected.entries()).map(([name, bump]) => ({ name, bump }));
    return {
      items,
      updateDownstreamPins: $('#chk-update-pins').checked,
      commitMessage: ($('#rel-commit-msg').value || '').trim() || null
    };
  }

  $('#btn-step-dryrun').addEventListener('click', async () => {
    try {
      const res = await api('/api/release/dry-run', { method: 'POST', body: JSON.stringify(buildReleasePayload()) });
      const box = $('#dryrun-results');
      box.classList.remove('hidden');
      const statusPill = res.canProceed ? `<span class="pill pill-green">Ready</span>` : `<span class="pill pill-red">Blocked</span>`;
      const checksHtml = res.checks.map(c => {
        const cls = c.level === 'error' ? 'pill-red' : (c.level === 'warn' ? 'pill-amber' : 'pill-green');
        return `<div class="dryrun-item"><span class="pill ${cls}">${esc(c.level.toUpperCase())}</span><strong>${esc(c.mod)}</strong><span>${esc(c.message)}</span></div>`;
      }).join('');
      box.innerHTML = `<div class="small"><strong>Step 1 Check Results</strong> ${statusPill}</div><div class="dryrun-list">${checksHtml}</div>`;
      if (res.canProceed) markStepDone('dryrun');
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-promote').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`Bump manifest versions and promote unreleased.md for ${payload.items.length} mod(s)?`)) return;
    try {
      const res = await api('/api/release/promote', { method: 'POST', body: JSON.stringify(payload) });
      toast(`Promoted ${res.updatedMods.length} mod(s) (${res.pinsUpdated} pin(s) updated).`, 'ok');
      markStepDone('promote');
      loadReleaseCandidates();
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-build').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    try { attachJob(await api('/api/release/build-package', { method: 'POST', body: JSON.stringify(payload) }), ok => { if (ok) markStepDone('build'); }); }
    catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-git').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`Commit current changes, create namespaced <Mod>/v* tags, and PUSH to GitHub?`)) return;
    try { attachJob(await api('/api/release/git-push', { method: 'POST', body: JSON.stringify(payload) }), ok => { if (ok) markStepDone('git'); }); }
    catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-publish').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`UPLOAD ${payload.items.map(i => i.name).join(', ')} to Thunderstore?`)) return;
    try { attachJob(await api('/api/release/publish', { method: 'POST', body: JSON.stringify(payload) }), ok => { if (ok) markStepDone('publish'); }); }
    catch (err) { toast(err.message, 'err'); }
  });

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

  // --- TAB 5: DUAL-PANE ROADMAPS & BACKLOG ---
  function updatePlanningDirtyUi() {
    const n = (state.rmDirty ? 1 : 0) + (state.blDirty ? 1 : 0);
    const btn = $('#btn-rm-save-both');
    btn.disabled = n === 0;
    btn.textContent = `Save Both (${n})`;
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
    updatePlanningDirtyUi();

    $('#rm-icon-slot').innerHTML = id === 'studio' ? '' : modIconHtml(pair.label, pair.hasIcon, 22);
    $('#rm-path').textContent = pair.roadmapPath;
    $('#bl-path').textContent = pair.backlogPath;
    $('#rm-missing-pill').classList.toggle('hidden', pair.roadmapExists);
    $('#bl-missing-pill').classList.toggle('hidden', pair.backlogExists);
    $('#rm-editor').value = pair.roadmapMarkdown;
    $('#bl-editor').value = pair.backlogMarkdown;
    $('#rm-preview').innerHTML = window.renderMarkdown(pair.roadmapMarkdown);
    $('#bl-preview').innerHTML = window.renderMarkdown(pair.backlogMarkdown);
  }

  function setPaneMode(pane, mode) {
    if (pane === 'rm') {
      state.rmMode = mode;
      $$('#rm-mode .seg').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
      $('#rm-preview').classList.toggle('hidden', mode !== 'preview');
      $('#rm-editor').classList.toggle('hidden', mode !== 'raw');
      if (mode === 'preview') $('#rm-preview').innerHTML = window.renderMarkdown($('#rm-editor').value);
    } else {
      state.blMode = mode;
      $$('#bl-mode .seg').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
      $('#bl-preview').classList.toggle('hidden', mode !== 'preview');
      $('#bl-editor').classList.toggle('hidden', mode !== 'raw');
      if (mode === 'preview') $('#bl-preview').innerHTML = window.renderMarkdown($('#bl-editor').value);
    }
  }

  function moveSelectionBetweenPanes(direction) {
    const srcPane = direction === 'toBacklog' ? 'rm' : 'bl';
    const dstPane = direction === 'toBacklog' ? 'bl' : 'rm';
    const srcTa = srcPane === 'rm' ? $('#rm-editor') : $('#bl-editor');
    const dstTa = dstPane === 'rm' ? $('#rm-editor') : $('#bl-editor');
    const srcMode = srcPane === 'rm' ? state.rmMode : state.blMode;

    let selected = '';
    if (srcMode === 'raw') {
      const start = srcTa.selectionStart, end = srcTa.selectionEnd;
      if (end > start) {
        selected = srcTa.value.slice(start, end).trim();
        if (selected) {
          srcTa.value = (srcTa.value.slice(0, start) + srcTa.value.slice(end)).replace(/\n{3,}/g, '\n\n');
        }
      }
    } else {
      selected = (window.getSelection()?.toString() || '').trim();
      if (selected) {
        const lines = srcTa.value.split(/\r?\n/);
        const needle = selected.split(/\r?\n/)[0].trim();
        const idx = lines.findIndex(l => l.includes(needle));
        if (idx !== -1) lines.splice(idx, 1);
        srcTa.value = lines.join('\n').replace(/\n{3,}/g, '\n\n');
      }
    }

    if (!selected) return toast(`Highlight text in ${srcPane === 'rm' ? 'Roadmap' : 'Backlog'} first.`, 'err');

    const snippet = selected.startsWith('-') || selected.startsWith('#') ? selected : `- ${selected}`;
    const existing = dstTa.value.trimEnd();
    dstTa.value = `${existing}\n${snippet}\n`;

    state.rmDirty = true;
    state.blDirty = true;
    updatePlanningDirtyUi();
    $('#rm-preview').innerHTML = window.renderMarkdown($('#rm-editor').value);
    $('#bl-preview').innerHTML = window.renderMarkdown($('#bl-editor').value);
    toast(`Moved snippet to ${dstPane === 'rm' ? 'Roadmap' : 'Backlog'} — click Save to persist.`, 'ok');
  }

  async function savePlanning(saveRm, saveBl) {
    try {
      const req = {
        roadmapMarkdown: saveRm ? $('#rm-editor').value : null,
        backlogMarkdown: saveBl ? $('#bl-editor').value : null
      };
      const pair = await api(`/api/planning/${encodeURIComponent(state.planningId)}`, { method: 'PUT', body: JSON.stringify(req) });
      state.planningPair = pair;
      if (saveRm) { state.rmDirty = false; $('#rm-missing-pill').classList.toggle('hidden', pair.roadmapExists); $('#rm-preview').innerHTML = window.renderMarkdown(pair.roadmapMarkdown); }
      if (saveBl) { state.blDirty = false; $('#bl-missing-pill').classList.toggle('hidden', pair.backlogExists); $('#bl-preview').innerHTML = window.renderMarkdown(pair.backlogMarkdown); }
      updatePlanningDirtyUi();
      toast(`Saved ${saveRm && saveBl ? 'Roadmap & Backlog' : (saveRm ? 'Roadmap' : 'Backlog')} for ${pair.label}`, 'ok');
    } catch (err) { toast(err.message, 'err'); }
  }

  $('#rm-select').addEventListener('change', (e) => loadPlanningPair(e.target.value));
  $$('#rm-mode .seg').forEach(b => b.addEventListener('click', () => setPaneMode('rm', b.dataset.mode)));
  $$('#bl-mode .seg').forEach(b => b.addEventListener('click', () => setPaneMode('bl', b.dataset.mode)));
  $('#rm-editor').addEventListener('input', () => { state.rmDirty = true; updatePlanningDirtyUi(); });
  $('#bl-editor').addEventListener('input', () => { state.blDirty = true; updatePlanningDirtyUi(); });
  $('#btn-rm-save').addEventListener('click', () => savePlanning(true, false));
  $('#btn-bl-save').addEventListener('click', () => savePlanning(false, true));
  $('#btn-rm-save-both').addEventListener('click', () => savePlanning(true, true));
  $('#btn-move-to-backlog').addEventListener('click', () => moveSelectionBetweenPanes('toBacklog'));
  $('#btn-move-to-roadmap').addEventListener('click', () => moveSelectionBetweenPanes('toRoadmap'));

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
