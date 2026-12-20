(() => {
  const state = {
    overview: null,
    activeProfile: '',
    activeTab: 'overview',
    // Release
    candidates: [],
    releaseSelected: new Map(), // name -> bump
    releaseFocusMod: null,
    // Changelogs
    changelogs: [],
    clMode: 'chronological',
    // Configs
    cfgMod: 'VikingWeapons',
    cfgData: null,
    cfgSourceEdits: new Map(), // section\u001Fkey -> value
    cfgCfgEdits: new Map(),    // section\u001Fkey -> value
    cfgCollapsed: new Set(),
    cfgNeedsRebuild: false,
    // Roadmaps
    roadmapItems: [],
    roadmapId: 'studio:backlog',
    roadmapMode: 'preview',
    roadmapRaw: '',
    // Jobs
    activeJobId: null,
    eventSource: null
  };

  const $ = (sel) => document.querySelector(sel);
  const $$ = (sel) => Array.from(document.querySelectorAll(sel));
  const esc = (s) => String(s ?? '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const keyOf = (sec, key) => `${sec}\u001F${key}`;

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

  // --- Tabs ---
  function switchTab(tab) {
    state.activeTab = tab;
    $$('#main-tabs .tab').forEach(b => b.classList.toggle('active', b.dataset.tab === tab));
    $$('.panel').forEach(p => p.classList.toggle('active', p.id === `tab-${tab}`));
    if (tab === 'overview') loadOverview(false);
    if (tab === 'release') loadReleaseCandidates();
    if (tab === 'changelogs') loadChangelogs();
    if (tab === 'configs') loadConfigs(state.cfgMod);
    if (tab === 'roadmaps') loadRoadmaps(state.roadmapId);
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
  function setConsoleOpen(open) {
    $('#console-drawer').classList.toggle('collapsed', !open);
  }
  $('#btn-toggle-console').addEventListener('click', () => {
    $('#console-drawer').classList.toggle('collapsed');
  });
  $('#btn-console-close').addEventListener('click', () => setConsoleOpen(false));

  function attachJob(job) {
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
      const el = $(sel);
      el.className = 'status-dot ' + (status === 'running' || status === 'succeeded' || status === 'failed' ? status : '');
    });
  }

  async function refreshJobList() {
    try {
      const jobs = await api('/api/jobs');
      const sel = $('#console-job-select');
      sel.innerHTML = jobs.map(j => `<option value="${esc(j.id)}" ${j.id === state.activeJobId ? 'selected' : ''}>${esc(j.title)} [${esc(j.status)}]</option>`).join('');
    } catch {}
  }

  $('#console-job-select').addEventListener('change', async (e) => {
    const id = e.target.value;
    if (!id) return;
    try {
      const job = await api(`/api/jobs/${id}`);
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

      $('#repo-sub').textContent = data.workspaceRoot;
      const tsStatus = data.thunderstoreOffline
        ? 'Thunderstore offline/cached'
        : (data.thunderstoreLastUpdated ? `Thunderstore synced ${fmtDate(data.thunderstoreLastUpdated)}` : 'Thunderstore ready');
      $('#overview-meta').textContent = `${data.mods.length} mods · Profile: ${data.activeProfile} · ${tsStatus}`;

      const profSel = $('#global-profile-select');
      profSel.innerHTML = data.profiles.map(p =>
        `<option value="${esc(p.name)}" ${p.name === data.activeProfile ? 'selected' : ''}>${esc(p.name)} (${p.deployedLocalCount} dev)</option>`
      ).join('');

      // Populate mod filter dropdowns once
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

  function deploymentBadge(m) {
    switch (m.deploymentState) {
      case 'LocalDevCurrent': return `<span class="pill pill-green">Local Dev</span>`;
      case 'LocalDevStale': return `<span class="pill pill-amber">Local Stale</span>`;
      case 'ThunderstoreOnly': return `<span class="pill pill-blue">Thunderstore</span>`;
      case 'ClashBoth': return `<span class="pill pill-red" title="Both local dev DLL and Thunderstore package exist in this profile!">⚠ Clash (Both)</span>`;
      default: return `<span class="pill pill-muted">Not Deployed</span>`;
    }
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
        const depsBtn = m.dependents.length > 0
          ? `<button class="btn btn-sm" data-act="build-deps" data-mod="${esc(m.name)}" title="Build + ${m.dependents.length} dependent(s): ${esc(m.dependents.join(', '))}">+Deps</button>`
          : '';
        const remBtn = m.hasLocalDevFolder
          ? `<button class="btn btn-sm btn-danger-outline" data-act="remove" data-mod="${esc(m.name)}" title="Delete local dev DLL folder only">Remove</button>`
          : '';

        return `
          <tr>
            <td class="mono muted small">${m.order}</td>
            <td>
              <div class="mod-cell-name">${esc(m.name)}</div>
              ${changeBadges.length ? `<div class="mod-cell-badges">${changeBadges.join('')}</div>` : ''}
            </td>
            <td><div class="deps-cell">${depChips}</div></td>
            <td><span class="pill ${localCls} mono">v${esc(m.localVersion)}</span></td>
            <td class="mono small muted">${tsText}</td>
            <td>${deploymentBadge(m)}</td>
            <td class="right">
              <div class="actions-cell">
                <button class="btn btn-sm" data-act="build" data-mod="${esc(m.name)}">Build</button>
                <button class="btn btn-sm btn-ghost" data-act="rebuild" data-mod="${esc(m.name)}">Rebuild</button>
                ${depsBtn}
                ${remBtn}
                <button class="btn btn-sm btn-ghost" data-act="configs" data-mod="${esc(m.name)}">Configs</button>
                <button class="btn btn-sm btn-ghost" data-act="roadmap" data-mod="${esc(m.name)}">Roadmap</button>
              </div>
            </td>
          </tr>`;
      }).join('');
    $('#overview-tbody').innerHTML = rows;
  }

  $('#overview-search').addEventListener('input', renderOverviewTable);
  $('#overview-tbody').addEventListener('click', async (e) => {
    const btn = e.target.closest('button[data-act]');
    if (!btn) return;
    const { act, mod } = btn.dataset;
    try {
      if (act === 'build') {
        attachJob(await api(`/api/mods/${mod}/build?rebuild=false&withDependents=false&profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' }));
      } else if (act === 'rebuild') {
        attachJob(await api(`/api/mods/${mod}/build?rebuild=true&withDependents=false&profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' }));
      } else if (act === 'build-deps') {
        attachJob(await api(`/api/mods/${mod}/build?rebuild=false&withDependents=true&profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' }));
      } else if (act === 'remove') {
        const res = await api(`/api/mods/${mod}/deployment?profile=${encodeURIComponent(state.activeProfile)}`, { method: 'DELETE' });
        toast(res.removed ? `Removed local dev folder for ${mod}` : `${mod} had no local dev folder`, 'ok');
        loadOverview(false);
      } else if (act === 'configs') {
        state.cfgMod = mod;
        $('#cfg-mod-select').value = mod;
        switchTab('configs');
      } else if (act === 'roadmap') {
        state.roadmapId = `mod:${mod}`;
        switchTab('roadmaps');
      }
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-build-solution').addEventListener('click', async () => {
    try { attachJob(await api('/api/solution/build', { method: 'POST' })); }
    catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-remove-all-local').addEventListener('click', async () => {
    if (!confirm(`Remove ALL local dev mod folders from profile "${state.activeProfile}"?\n(Thunderstore packages and .cfg files are NOT touched.)`)) return;
    try {
      const res = await api(`/api/deployments/local?profile=${encodeURIComponent(state.activeProfile)}`, { method: 'DELETE' });
      toast(`Removed ${res.removedCount} local dev deployment(s) from ${res.profile}`, 'ok');
      loadOverview(false);
    } catch (err) { toast(err.message, 'err'); }
  });

  // --- TAB 2: RELEASE ---
  async function loadReleaseCandidates() {
    try {
      state.candidates = await api('/api/release/candidates');
      renderReleaseList();
      if (state.releaseFocusMod) renderReleaseEditor(state.releaseFocusMod);
    } catch (err) { toast(`Release load failed: ${err.message}`, 'err'); }
  }

  function renderReleaseList() {
    const el = $('#release-mod-list');
    el.innerHTML = state.candidates.map(c => {
      const isSel = state.releaseSelected.has(c.name);
      const bump = state.releaseSelected.get(c.name) || 'Keep';
      const focused = state.releaseFocusMod === c.name;
      const badge = c.hasChangesSinceRelease
        ? `<span class="pill pill-gold">Changed</span>`
        : `<span class="pill pill-muted">Clean</span>`;
      const pinWarn = c.pinWarnings.length > 0
        ? `<span class="pill pill-amber" title="${esc(c.pinWarnings.map(p => `${p.dependency}: ${p.pinnedVersion} -> ${p.currentVersion}`).join(', '))}">Pin drift</span>`
        : '';

      return `
        <div class="rel-mod-row ${isSel ? 'selected' : ''} ${focused ? 'focused' : ''}" data-mod="${esc(c.name)}">
          <input type="checkbox" ${isSel ? 'checked' : ''} data-chk="${esc(c.name)}" />
          <div>
            <div class="rel-mod-title">${esc(c.name)} <span class="mono muted small">v${esc(c.localVersion)}</span></div>
            <div class="rel-mod-sub">${badge}${pinWarn}<span>TS: ${c.thunderstoreVersion ? 'v' + esc(c.thunderstoreVersion) : '—'}</span></div>
          </div>
          <select class="input input-sm" data-bump="${esc(c.name)}" ${isSel ? '' : 'disabled'}>
            ${['Keep', 'Patch', 'Minor', 'Major'].map(b => `<option value="${b}" ${bump === b ? 'selected' : ''}>${b}</option>`).join('')}
          </select>
        </div>`;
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
    }
  });

  function renderReleaseEditor(modName) {
    const c = state.candidates.find(x => x.name === modName);
    if (!c) return;
    $('#rel-editor-title').textContent = `${c.name} — v${c.localVersion}`;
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
          <textarea id="rel-unreleased-ta" class="code-editor" spellcheck="false" placeholder="### Added\n- Player-facing summary...">${esc(c.unreleasedMarkdown)}</textarea>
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
  });

  $('#btn-release-clear').addEventListener('click', () => {
    state.releaseSelected.clear();
    $('#dryrun-results').classList.add('hidden');
    renderReleaseList();
  });

  function buildReleasePayload() {
    const items = Array.from(state.releaseSelected.entries()).map(([name, bump]) => ({ name, bump }));
    return { items, updateDownstreamPins: $('#chk-update-pins').checked };
  }

  $('#btn-step-dryrun').addEventListener('click', async () => {
    try {
      const res = await api('/api/release/dry-run', { method: 'POST', body: JSON.stringify(buildReleasePayload()) });
      const box = $('#dryrun-results');
      box.classList.remove('hidden');
      const statusPill = res.canProceed ? `<span class="pill pill-green">Ready</span>` : `<span class="pill pill-red">Blocked</span>`;
      const targetsHtml = res.targets.map(t => `<span class="pill pill-gold mono">${esc(t.name)} ${esc(t.currentVersion)} → ${esc(t.targetVersion)}</span>`).join(' ');
      const checksHtml = res.checks.map(c => {
        const cls = c.level === 'error' ? 'pill-red' : (c.level === 'warn' ? 'pill-amber' : 'pill-green');
        return `<div class="dryrun-item"><span class="pill ${cls}">${esc(c.level.toUpperCase())}</span><strong>${esc(c.mod)}</strong><span>${esc(c.message)}</span></div>`;
      }).join('');
      box.innerHTML = `<div class="card-title-row"><div class="card-title">Step 1 Dry-Run Results ${statusPill}</div><div>${targetsHtml}</div></div><div class="dryrun-list">${checksHtml}</div>`;
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-promote').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`Promote unreleased.md and bump versions for ${payload.items.length} mod(s)?`)) return;
    try {
      const res = await api('/api/release/promote', { method: 'POST', body: JSON.stringify(payload) });
      toast(`Promoted ${res.updatedMods.length} mod(s) (${res.pinsUpdated} pin(s) updated).`, 'ok');
      loadReleaseCandidates();
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-build').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    try { attachJob(await api('/api/release/build-package', { method: 'POST', body: JSON.stringify(payload) })); }
    catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-git').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`Commit ALL current workspace changes, create namespaced tags, and PUSH to GitHub origin/main?`)) return;
    try { attachJob(await api('/api/release/git-push', { method: 'POST', body: JSON.stringify(payload) })); }
    catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-step-publish').addEventListener('click', async () => {
    const payload = buildReleasePayload();
    if (!payload.items.length) return toast('Select at least one mod first.', 'err');
    if (!confirm(`PUBLISH ${payload.items.map(i => i.name).join(', ')} to Thunderstore?`)) return;
    try { attachJob(await api('/api/release/publish', { method: 'POST', body: JSON.stringify(payload) })); }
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
    const q = ($('#cl-search').value || '').toLowerCase().trim();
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
    state.cfgNeedsRebuild = false;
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

    if (side === 'src' && !entry.hasSource) return `<span class="muted small">No C# binding</span>`;
    if (side === 'cfg' && !entry.hasCfg) return `<span class="muted small">Missing in .cfg</span>`;

    if (entry.valueType === 'Boolean') {
      const bVal = String(val).toLowerCase() === 'true';
      return `<select class="input input-sm" ${dataAttr} ${disAttr}>
        <option value="true" ${bVal ? 'selected' : ''}>true</option>
        <option value="false" ${!bVal ? 'selected' : ''}>false</option>
      </select>`;
    }

    if (entry.acceptableValues && entry.acceptableValues.length > 0) {
      return `<select class="input input-sm" ${dataAttr} ${disAttr}>
        ${entry.acceptableValues.map(av => `<option value="${esc(av)}" ${String(av).toLowerCase() === String(val).toLowerCase() ? 'selected' : ''}>${esc(av)}</option>`).join('')}
      </select>`;
    }

    if (entry.valueType === 'Int32' || entry.valueType === 'Single' || entry.valueType === 'Double') {
      const step = entry.valueType === 'Int32' ? '1' : 'any';
      const minA = entry.min != null ? `min="${entry.min}"` : '';
      const maxA = entry.max != null ? `max="${entry.max}"` : '';
      const rangeHint = (entry.min != null || entry.max != null) ? `<span class="cfg-range">range: ${entry.min ?? '−∞'} .. ${entry.max ?? '+∞'}</span>` : '';
      return `<input type="number" class="input input-sm mono" step="${step}" ${minA} ${maxA} value="${esc(val)}" ${dataAttr} ${disAttr} />${rangeHint}`;
    }

    return `<input type="text" class="input input-sm mono" value="${esc(val)}" ${dataAttr} ${disAttr} />`;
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
          const liveDiff = e.hasSource && e.hasCfg && String(sv).toLowerCase() !== String(cv).toLowerCase();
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
        const dirty = state.cfgSourceEdits.has(k) || state.cfgCfgEdits.has(k);
        const srcDisabled = !e.hasSource || !e.sourceEditable || !e.hasCfg;
        const cfgDisabled = !e.hasSource || !e.hasCfg;
        return `
          <div class="cfg-row ${e.isDiff ? 'is-diff' : ''} ${dirty ? 'is-dirty' : ''}">
            <div>
              <div class="cfg-key">${esc(e.key)} ${e.isAdminOnly ? '<span class="pill pill-muted">server</span>' : ''} ${!e.sourceEditable && e.hasSource ? '<span class="pill pill-amber">expr</span>' : ''}</div>
              ${e.description ? `<div class="cfg-desc">${esc(e.description)}</div>` : ''}
            </div>
            <div class="cfg-input-wrap">${renderInput('src', e)}</div>
            <div class="cfg-sync-btns">
              <button class="btn btn-sm" title="Copy live .cfg -> C# default" data-cfg-sync="pull" data-sec="${esc(e.section)}" data-key="${esc(e.key)}" ${srcDisabled ? 'disabled' : ''}>←</button>
              <button class="btn btn-sm" title="Copy C# default -> live .cfg" data-cfg-sync="push" data-sec="${esc(e.section)}" data-key="${esc(e.key)}" ${cfgDisabled ? 'disabled' : ''}>→</button>
            </div>
            <div class="cfg-input-wrap">${renderInput('cfg', e)}</div>
          </div>`;
      }).join('');

      return `
        <div class="cfg-section">
          <div class="cfg-section-head" data-sec-toggle="${esc(sec.name)}">
            <div class="cfg-section-title">
              <span>${collapsed ? '▸' : '▾'}</span>
              <span>[${esc(sec.name)}]</span>
              ${sec.diffCount ? `<span class="pill pill-amber">${sec.diffCount} diff</span>` : `<span class="pill pill-green">synced</span>`}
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
    const k = keyOf(el.dataset.sec, el.dataset.key);
    if (el.dataset.side === 'src') state.cfgSourceEdits.set(k, el.value);
    else state.cfgCfgEdits.set(k, el.value);
    updateCfgSaveBar();
    const row = el.closest('.cfg-row');
    if (row) row.classList.add('is-dirty');
  });

  $('#cfg-sections-container').addEventListener('click', (e) => {
    const syncBtn = e.target.closest('button[data-cfg-sync]');
    if (syncBtn) {
      const { cfgSync, sec, key } = syncBtn.dataset;
      const entry = state.cfgData.sections.find(s => s.name === sec)?.entries.find(x => x.key === key);
      if (!entry) return;
      const k = keyOf(sec, key);
      if (cfgSync === 'pull') state.cfgSourceEdits.set(k, effectiveVal('cfg', entry));
      else state.cfgCfgEdits.set(k, effectiveVal('src', entry));
      updateCfgSaveBar();
      renderConfigSections();
      return;
    }

    const secBtn = e.target.closest('button[data-sec-sync]');
    if (secBtn) {
      e.stopPropagation();
      const { secSync, sec } = secBtn.dataset;
      const section = state.cfgData.sections.find(s => s.name === sec);
      if (!section) return;
      section.entries.forEach(entry => {
        if (!entry.hasSource || !entry.hasCfg) return;
        const k = keyOf(entry.section, entry.key);
        if (secSync === 'pull' && entry.sourceEditable) state.cfgSourceEdits.set(k, effectiveVal('cfg', entry));
        if (secSync === 'push') state.cfgCfgEdits.set(k, effectiveVal('src', entry));
      });
      updateCfgSaveBar();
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
    if (!state.cfgData) return;
    state.cfgData.sections.forEach(s => s.entries.forEach(entry => {
      if (entry.hasSource && entry.sourceEditable && entry.hasCfg) {
        state.cfgSourceEdits.set(keyOf(entry.section, entry.key), effectiveVal('cfg', entry));
      }
    }));
    updateCfgSaveBar();
    renderConfigSections();
  });

  $('#btn-cfg-push-mod').addEventListener('click', () => {
    if (!state.cfgData) return;
    state.cfgData.sections.forEach(s => s.entries.forEach(entry => {
      if (entry.hasSource && entry.hasCfg) {
        state.cfgCfgEdits.set(keyOf(entry.section, entry.key), effectiveVal('src', entry));
      }
    }));
    updateCfgSaveBar();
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
    const req = {
      profile: state.activeProfile,
      sourceEdits: parseMap(state.cfgSourceEdits),
      cfgEdits: parseMap(state.cfgCfgEdits)
    };
    try {
      const res = await api(`/api/configs/${encodeURIComponent(state.cfgMod)}/save`, { method: 'POST', body: JSON.stringify(req) });
      if (res.errors?.length) {
        toast(`Saved with errors: ${res.errors.join('; ')}`, 'err');
      } else {
        toast(`Saved ${res.sourceUpdated} C# default(s) and ${res.cfgUpdated} .cfg value(s)`, 'ok');
      }
      const hadSource = res.sourceUpdated > 0;
      await loadConfigs(state.cfgMod);
      if (hadSource) {
        state.cfgNeedsRebuild = true;
        $('#btn-cfg-rebuild').classList.remove('hidden');
      }
    } catch (err) { toast(err.message, 'err'); }
  });

  $('#btn-cfg-rebuild').addEventListener('click', async () => {
    try {
      attachJob(await api(`/api/mods/${state.cfgMod}/build?rebuild=false&withDependents=false&profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' }));
    } catch (err) { toast(err.message, 'err'); }
  });

  // --- TAB 5: ROADMAPS ---
  async function loadRoadmaps(selectId) {
    try {
      state.roadmapItems = await api('/api/roadmaps');
      const sel = $('#rm-select');
      const studio = state.roadmapItems.filter(i => i.group === 'Studio');
      const mods = state.roadmapItems.filter(i => i.group === 'Mod');
      sel.innerHTML = `<optgroup label="Studio">${studio.map(i => `<option value="${esc(i.id)}">${esc(i.label)}${i.exists ? '' : ' (new)'}</option>`).join('')}</optgroup>`
        + `<optgroup label="Mods">${mods.map(i => `<option value="${esc(i.id)}">${esc(i.label)}${i.exists ? '' : ' (missing)'}</option>`).join('')}</optgroup>`;
      const target = selectId || state.roadmapId;
      sel.value = target;
      await loadRoadmapDoc(target);
    } catch (err) { toast(err.message, 'err'); }
  }

  async function loadRoadmapDoc(id) {
    state.roadmapId = id;
    const doc = await api(`/api/roadmaps/${encodeURIComponent(id)}`);
    state.roadmapRaw = doc.markdown;
    $('#rm-meta').textContent = `${doc.relativePath}${doc.exists ? '' : ' (not created yet — click Save to create)'}`;
    $('#rm-editor').value = doc.markdown;
    $('#rm-preview').innerHTML = window.renderMarkdown(doc.markdown);
  }

  function applyRoadmapMode(mode) {
    state.roadmapMode = mode;
    $$('#rm-mode .seg').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
    $('#rm-preview').classList.toggle('hidden', mode !== 'preview');
    $('#rm-editor').classList.toggle('hidden', mode !== 'raw');
    if (mode === 'preview') {
      $('#rm-preview').innerHTML = window.renderMarkdown($('#rm-editor').value);
    }
  }

  $('#rm-select').addEventListener('change', (e) => loadRoadmapDoc(e.target.value));
  $$('#rm-mode .seg').forEach(b => b.addEventListener('click', () => applyRoadmapMode(b.dataset.mode)));
  $('#btn-rm-save').addEventListener('click', async () => {
    try {
      const md = $('#rm-editor').value;
      const doc = await api(`/api/roadmaps/${encodeURIComponent(state.roadmapId)}`, { method: 'PUT', body: JSON.stringify({ markdown: md }) });
      state.roadmapRaw = doc.markdown;
      $('#rm-preview').innerHTML = window.renderMarkdown(doc.markdown);
      $('#rm-meta').textContent = `${doc.relativePath}`;
      toast(`Saved ${doc.relativePath}`, 'ok');
    } catch (err) { toast(err.message, 'err'); }
  });

  // --- TAB 6: TOOLS ---
  async function loadTools() {
    try {
      const tools = await api('/api/tools');
      $('#tools-grid').innerHTML = tools.map(t => `
        <div class="card tool-card">
          <div class="tool-card-head">
            <h3>${esc(t.name)}</h3>
            <span class="pill ${t.hasOutput ? 'pill-green' : 'pill-muted'}">${t.hasOutput ? 'Ready' : 'Run to generate'}</span>
          </div>
          <p class="muted small">${esc(t.description)}</p>
          <div class="small mono muted">${esc(t.outputSummary || '')}${t.lastGeneratedUtc ? ` · ${fmtDate(t.lastGeneratedUtc)}` : ''}</div>
          <div class="tool-card-footer">
            <button class="btn btn-gold" data-tool-run="${esc(t.id)}">${esc(t.ActionLabel || t.actionLabel)}</button>
            ${t.openUrl && t.hasOutput ? `<a class="btn" href="${esc(t.openUrl)}" target="_blank" rel="noopener">Open in New Tab ↗</a>` : ''}
          </div>
        </div>`).join('');
    } catch (err) { toast(err.message, 'err'); }
  }

  $('#btn-tools-refresh').addEventListener('click', loadTools);
  $('#tools-grid').addEventListener('click', async (e) => {
    const btn = e.target.closest('button[data-tool-run]');
    if (!btn) return;
    try {
      attachJob(await api(`/api/tools/${btn.dataset.toolRun}/run?profile=${encodeURIComponent(state.activeProfile)}`, { method: 'POST' }));
    } catch (err) { toast(err.message, 'err'); }
  });

  // Initial load
  loadOverview(false);
})();
