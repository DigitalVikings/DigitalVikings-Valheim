using System.Text;
using System.Text.Json;
using VikingClimate.Features.Temperature.Simulation;

namespace VikingClimate.Tests;

public static class DashboardGenerator
{
    public static string Generate(IReadOnlyList<ThermalSimulationReport> reports)
    {
        var payload = reports.Select(r => new
        {
            buildName = r.BuildName,
            eqAvg = Math.Round(r.EquilibriumAvgPieceTemp, 2),
            eqMin = Math.Round(r.EquilibriumMinPieceTemp, 2),
            eqMax = Math.Round(r.EquilibriumMaxPieceTemp, 2),
            eqStruct = Math.Round(r.EquilibriumStructuralWarmth, 2),
            eqFlame = Math.Round(r.EquilibriumDirectFlameWarmth, 2),
            totalFireWatts = Math.Round(r.TotalFirePowerWatts, 1),
            totalAbsorbedWatts = Math.Round(r.TotalAbsorbedWatts, 1),
            timeToEqSec = r.TimeToEquilibriumSeconds,
            fireOffSec = r.FireOffTimeSeconds,
            reachedEq = r.ReachedEquilibrium,
            nodeCount = r.NodeCount,
            edgeCount = r.EdgeCount,
            fires = r.Fires.Select(f => new
            {
                name = f.Name,
                fireType = f.FireType,
                x = f.Position.X,
                y = f.Position.Y,
                z = f.Position.Z,
                isActive = f.IsActive
            }),
            nodes = r.EquilibriumNodes.Select(n => new
            {
                id = n.Id,
                name = n.Name,
                mat = n.MaterialType,
                x = Math.Round(n.Position.X, 3),
                y = Math.Round(n.Position.Y, 3),
                z = Math.Round(n.Position.Z, 3),
                sx = Math.Round(n.BoundsSize.X, 2),
                sy = Math.Round(n.BoundsSize.Y, 2),
                sz = Math.Round(n.BoundsSize.Z, 2),
                temp = Math.Round(n.CurrentTemperature, 2),
                flux = Math.Round(n.DirectHeatFlux, 2),
                effAirLoss = Math.Round(n.EffectiveAirLossRate, 3),
                cover = Math.Round(n.CoverPercentage, 2),
                boxes = n.Boxes.Select(b => new
                {
                    cx = Math.Round(b.Center.X, 3),
                    cy = Math.Round(b.Center.Y, 3),
                    cz = Math.Round(b.Center.Z, 3),
                    sx = Math.Round(b.Size.X, 3),
                    sy = Math.Round(b.Size.Y, 3),
                    sz = Math.Round(b.Size.Z, 3),
                    qx = Math.Round(b.Rotation.X, 4),
                    qy = Math.Round(b.Rotation.Y, 4),
                    qz = Math.Round(b.Rotation.Z, 4),
                    qw = Math.Round(b.Rotation.W, 4)
                }),
                tris = n.Triangles.Select(t => new[]
                {
                    Math.Round(t.A.X, 3), Math.Round(t.A.Y, 3), Math.Round(t.A.Z, 3),
                    Math.Round(t.B.X, 3), Math.Round(t.B.Y, 3), Math.Round(t.B.Z, 3),
                    Math.Round(t.C.X, 3), Math.Round(t.C.Y, 3), Math.Round(t.C.Z, 3)
                }),
                series = r.NodeTemperatureSeries.TryGetValue(n.Id, out var ns)
                    ? ns.Select(v => Math.Round(v, 2))
                    : Array.Empty<double>()
            }),
            series = r.TimeSeries.Select(pt => new
            {
                t = pt.TimeSeconds,
                fireOn = pt.FireActive,
                avg = Math.Round(pt.AvgPieceTemp, 2),
                min = Math.Round(pt.MinPieceTemp, 2),
                max = Math.Round(pt.MaxPieceTemp, 2)
            })
        });

        string json = JsonSerializer.Serialize(payload);
        string html = BuildHtmlTemplate().Replace("__REPORT_DATA_JSON__", json);

        string reportsDir = Path.Combine(BuildFactory.GetProjectRoot(), "Reports");
        Directory.CreateDirectory(reportsDir);
        string outPath = Path.Combine(reportsDir, "dashboard.html");
        File.WriteAllText(outPath, html, Encoding.UTF8);
        return outPath;
    }

    private static string BuildHtmlTemplate() => """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>VikingClimate — Test Suite Equilibrium Dashboard</title>
  <style>
    :root {
      --bg: #0f1318;
      --panel: #171d24;
      --panel-alt: #1e2630;
      --border: #2c3746;
      --text: #e6edf3;
      --muted: #8b9bb0;
      --accent: #f0883e;
      --mono: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
    }
    * { box-sizing: border-box; }
    body { margin: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; background: var(--bg); color: var(--text); font-size: 13px; }
    header { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px; padding: 14px 20px; background: var(--panel); border-bottom: 1px solid var(--border); }
    header h1 { margin: 0; font-size: 17px; font-weight: 600; }
    header .sub { color: var(--muted); font-size: 12px; }
    select, button, input[type="number"] { background: var(--panel-alt); color: var(--text); border: 1px solid var(--border); border-radius: 6px; padding: 6px 10px; font-size: 12px; }
    button { cursor: pointer; }
    button:hover { background: #27313d; }
    button.active { background: var(--accent); color: #111; border-color: var(--accent); font-weight: 600; }
    .container { max-width: 1650px; margin: 0 auto; padding: 14px 20px 26px; }
    .kpi-row { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 10px; margin-bottom: 14px; }
    .kpi { background: var(--panel); border: 1px solid var(--border); border-radius: 8px; padding: 10px 12px; }
    .kpi .label { color: var(--muted); font-size: 11px; text-transform: uppercase; letter-spacing: 0.4px; }
    .kpi .val { font-size: 20px; font-weight: 700; font-family: var(--mono); margin-top: 3px; }
    .kpi .sub { font-size: 11px; color: var(--muted); margin-top: 3px; }
    .viz-grid { display: grid; grid-template-columns: 1.12fr 1fr; gap: 14px; margin-bottom: 14px; }
    @media (max-width: 1000px) { .viz-grid { grid-template-columns: 1fr; } }
    .card { background: var(--panel); border: 1px solid var(--border); border-radius: 8px; padding: 12px 14px; margin-bottom: 14px; }
    .card h2 { margin: 0 0 10px; font-size: 12px; text-transform: uppercase; letter-spacing: 0.6px; color: var(--muted); display: flex; justify-content: space-between; align-items: center; gap: 8px; flex-wrap: wrap; }
    canvas { width: 100%; background: #0b0e12; border: 1px solid var(--border); border-radius: 6px; display: block; }
    .inspector { margin-top: 8px; padding: 8px 10px; background: var(--panel-alt); border: 1px solid var(--border); border-radius: 6px; font-family: var(--mono); font-size: 11px; color: var(--muted); min-height: 36px; display: flex; justify-content: space-between; align-items: center; gap: 8px; flex-wrap: wrap; }
    .legend-bar { display: flex; flex-wrap: wrap; gap: 14px; font-size: 11px; color: var(--muted); margin-top: 8px; align-items: center; }
    .legend-item { display: inline-flex; align-items: center; gap: 5px; }
    .swatch { width: 14px; height: 3px; border-radius: 2px; display: inline-block; }
    table { width: 100%; border-collapse: collapse; font-size: 12px; }
    th, td { padding: 8px 10px; border-bottom: 1px solid var(--border); text-align: right; }
    th:first-child, td:first-child { text-align: left; }
    th { color: var(--muted); font-weight: 600; font-size: 11px; text-transform: uppercase; }
    tbody tr { cursor: pointer; transition: background 0.12s; }
    tbody tr:hover { background: rgba(255, 255, 255, 0.05); }
    tbody tr.selected { background: rgba(240, 136, 62, 0.16); outline: 1px solid rgba(240, 136, 62, 0.45); }
  </style>
</head>
<body>
  <header>
    <div>
      <h1>VikingClimate — C# Test Suite Equilibrium Dashboard</h1>
      <div class="sub">Generated directly from <code>ThermalSolverCore</code> (outdoor temp acts as a pure additive offset)</div>
    </div>
    <div style="display:flex;gap:10px;align-items:center;flex-wrap:wrap;">
      <label>Build: <select id="buildSelect"></select></label>
      <label>Outdoor Preset:
        <select id="biomePreset">
          <option value="15">Meadows (15°C)</option>
          <option value="10">Black Forest (10°C)</option>
          <option value="2">Swamp / Rain (2°C)</option>
          <option value="-15">Mountain (-15°C)</option>
          <option value="-25">Deep North (-25°C)</option>
          <option value="35">Ashlands (35°C)</option>
        </select>
      </label>
      <label>Outdoor °C: <input type="number" id="outdoorInput" value="15" step="1" min="-50" max="50" style="width:68px;text-align:right;font-family:var(--mono);" /></label>
    </div>
  </header>

  <div class="container">
    <div class="kpi-row">
      <div class="kpi"><div class="label">Wattage Input / Produced</div><div class="val" id="kPower">—</div><div class="sub" id="kPowerSub">—</div></div>
      <div class="kpi"><div class="label">Avg Piece Temp (Eq.)</div><div class="val" id="kAvg">—</div><div class="sub" id="kRange">—</div></div>
      <div class="kpi"><div class="label">Temp Above Ambient (ΔT)</div><div class="val" id="kDelta">—</div><div class="sub" id="kAmbientSub">—</div></div>
      <div class="kpi"><div class="label">Time to Equilibrium</div><div class="val" id="kTimeEq">—</div><div class="sub" id="kFireOffSub">—</div></div>
    </div>

    <div class="viz-grid">
      <div class="card">
        <h2>
          <span>Structure Viewer (Material Shaded + Temp Corner)</span>
          <span style="display:flex;gap:6px;flex-wrap:wrap;">
            <button id="v3d" class="active">3D Orbit</button>
            <button id="vPlan">Top Plan</button>
            <button id="vSide">Side Elev</button>
            <button id="btnHideRoof">Hide Roof</button>
          </span>
        </h2>
        <canvas id="structCanvas" width="660" height="410"></canvas>
        <div class="inspector" id="pieceInspector">
          <span>Drag to orbit in 3D. Click any piece to plot its curve (click again to close).</span>
        </div>
      </div>

      <div class="card">
        <h2>
          <span>Heat Over Time (Full Equilibrium + Cool-Down)</span>
          <span id="selectedPieceBadge" style="font-size:11px;color:#e879f9;text-transform:none;"></span>
        </h2>
        <canvas id="curveCanvas" width="600" height="410"></canvas>
        <div class="legend-bar">
          <span class="legend-item"><span class="swatch" style="background:#111827;border:1px solid #fff;"></span>Avg Piece °C</span>
          <span class="legend-item"><span class="swatch" style="background:#1d4ed8;"></span>Min Piece °C</span>
          <span class="legend-item"><span class="swatch" style="background:#b91c1c;"></span>Max Piece °C</span>
          <span class="legend-item"><span class="swatch" style="background:#d946ef;"></span>Eq. Line</span>
          <span class="legend-item" id="pieceLegendItem" style="display:none;"><span class="swatch" style="background:#111827;border:1px dashed #e879f9;"></span><span id="pieceLegendText">Selected Piece</span></span>
        </div>
      </div>
    </div>

    <div class="card">
      <h2>All Test Builds — Equilibrium Summary <span style="font-size:11px;text-transform:none;font-weight:400;">Click any row to switch build</span></h2>
      <div style="overflow-x:auto;">
        <table>
          <thead>
            <tr>
              <th>Build</th>
              <th>Pieces / Edges</th>
              <th>Wattage Input / Produced</th>
              <th>ΔT Above Ambient</th>
              <th>Eq. Avg Temp</th>
              <th>Eq. Min / Max</th>
              <th>Time to Eq.</th>
            </tr>
          </thead>
          <tbody id="buildsTableBody"></tbody>
        </table>
      </div>
    </div>
  </div>

  <script>
    const REPORTS = __REPORT_DATA_JSON__;
    const buildSel = document.getElementById('buildSelect');
    REPORTS.forEach(r => {
      const o = document.createElement('option');
      o.value = r.buildName;
      o.textContent = r.buildName;
      buildSel.appendChild(o);
    });

    let outdoorTemp = 15;
    let viewMode = '3d';
    let hideRoof = false;
    let yaw = 0.65, pitch = 0.45, dragging = false, movedDuringDrag = false, lastX = 0, lastY = 0;
    let hoveredId = null;
    let selectedId = null;
    let hitPolys = [];

    const MATERIAL_COLORS = {
      Wood:     '#b07d4f',
      CoreWood: '#7a4b2a',
      Stone:    '#8c929a',
      Metal:    '#4b5563',
      Crystal:  '#67e8f9'
    };

    // Bright, solid (no alpha) horizontal bands
    const THERMAL_BANDS = [
      { min: -100, max: -12, label: 'Hypothermia',     color: '#93c5fd' },
      { min: -12,  max: 0,   label: 'Numbing Frost',   color: '#bae6fd' },
      { min: 0,    max: 8,   label: 'Bitter Cold',     color: '#dbeafe' },
      { min: 8,    max: 18,  label: 'Chilly',          color: '#e0f2fe' },
      { min: 18,   max: 26,  label: 'Comfort (18-26)', color: '#bbf7d0' },
      { min: 26,   max: 35,  label: 'Warm',            color: '#fef08a' },
      { min: 35,   max: 45,  label: 'Heat Exhaustion', color: '#fed7aa' },
      { min: 45,   max: 55,  label: 'Hyperthermia',    color: '#fecaca' },
      { min: 55,   max: 200, label: 'Scorching',       color: '#fca5a5' }
    ];
    const BAND_BOUNDARIES = [-12, 0, 8, 18, 26, 35, 45, 55];

    function tempColor(t) {
      if (t < 0) return '#2563eb';
      if (t < 10) return '#0ea5e9';
      if (t < 18) return '#38bdf8';
      if (t <= 26) return '#16a34a';
      if (t <= 35) return '#ca8a04';
      return '#dc2626';
    }

    function shadeHex(hex, factor) {
      const r = parseInt(hex.slice(1, 3), 16);
      const g = parseInt(hex.slice(3, 5), 16);
      const b = parseInt(hex.slice(5, 7), 16);
      return `rgb(${Math.min(255, Math.round(r * factor))},${Math.min(255, Math.round(g * factor))},${Math.min(255, Math.round(b * factor))})`;
    }

    function currentReport() {
      return REPORTS.find(r => r.buildName === buildSel.value) || REPORTS[0];
    }

    function projectPt(x, y, z, cx, cy, scale) {
      if (viewMode === 'plan') return { sx: cx + x * scale, sy: cy + z * scale, depth: y };
      if (viewMode === 'side') return { sx: cx + x * scale, sy: cy - (y - 2) * scale, depth: z };
      const cyaw = Math.cos(yaw), syaw = Math.sin(yaw);
      const cp = Math.cos(pitch), sp = Math.sin(pitch);
      const rx = x * cyaw - z * syaw;
      const rz = x * syaw + z * cyaw;
      const ry = (y - 2) * cp - rz * sp;
      const depth = (y - 2) * sp + rz * cp;
      return { sx: cx + rx * scale, sy: cy - ry * scale, depth };
    }

    function rotateQuat(vx, vy, vz, qx, qy, qz, qw) {
      const tx = 2 * (qy * vz - qz * vy);
      const ty = 2 * (qz * vx - qx * vz);
      const tz = 2 * (qx * vy - qy * vx);
      return [
        vx + qw * tx + (qy * tz - qz * ty),
        vy + qw * ty + (qz * tx - qx * tz),
        vz + qw * tz + (qx * ty - qy * tx)
      ];
    }

    function polyNormalShade(pts3) {
      const a = pts3[0], b = pts3[1], c = pts3[2];
      const ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2];
      const vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
      let nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
      const len = Math.sqrt(nx * nx + ny * ny + nz * nz) || 1;
      nx /= len; ny /= len; nz /= len;
      const dot = Math.abs(nx * 0.35 + ny * 0.85 + nz * 0.40);
      return 0.58 + 0.42 * Math.min(1, dot);
    }

    function drawStructure(rep) {
      const canvas = document.getElementById('structCanvas');
      const ctx = canvas.getContext('2d');
      ctx.clearRect(0, 0, canvas.width, canvas.height);

      let maxR = 4;
      for (const n of rep.nodes) {
        maxR = Math.max(maxR, Math.abs(n.x) + n.sx * 0.6, Math.abs(n.z) + n.sz * 0.6, Math.abs(n.y) + n.sy * 0.6);
      }
      const scale = Math.min(canvas.width, canvas.height) / (maxR * 2.15);
      const cx = canvas.width / 2, cy = canvas.height / 2;

      const visibleNodes = rep.nodes.filter(n => !(hideRoof && n.name.toLowerCase().includes('roof')));
      const allPolys = [];
      const BOX_FACES = [
        [4, 5, 6, 7], [0, 1, 5, 4], [2, 3, 7, 6],
        [1, 2, 6, 5], [3, 0, 4, 7], [3, 2, 1, 0]
      ];

      function emitBoxPolys(n, bx, by, bz, sx, sy, sz, qx, qy, qz, qw) {
        const hx = Math.max(0.06, sx * 0.5), hy = Math.max(0.06, sy * 0.5), hz = Math.max(0.06, sz * 0.5);
        const local = [
          [-hx, -hy, -hz], [hx, -hy, -hz], [hx, -hy, hz], [-hx, -hy, hz],
          [-hx,  hy, -hz], [hx,  hy, -hz], [hx,  hy, hz], [-hx,  hy, hz]
        ];
        const world = local.map(v => {
          const r = rotateQuat(v[0], v[1], v[2], qx, qy, qz, qw);
          return [bx + r[0], by + r[1], bz + r[2]];
        });
        const proj = world.map(w => projectPt(w[0], w[1], w[2], cx, cy, scale));
        const faceList = BOX_FACES.map(idx => {
          const pts3 = idx.map(i => world[i]);
          const pts2 = idx.map(i => proj[i]);
          const avgDepth = pts2.reduce((s, p) => s + p.depth, 0) / 4;
          return { pts3, pts2, avgDepth };
        }).sort((a, b) => a.avgDepth - b.avgDepth).slice(3);

        faceList.forEach((f, fi) => {
          allPolys.push({
            n,
            pts2: f.pts2,
            depth: f.avgDepth,
            shade: polyNormalShade(f.pts3),
            hasCorner: fi === faceList.length - 1
          });
        });
      }

      for (const n of visibleNodes) {
        if (n.tris && n.tris.length > 0) {
          let bestIdx = -1, bestDepth = -Infinity;
          const nodePolys = [];
          for (const t of n.tris) {
            const pts3 = [[t[0], t[1], t[2]], [t[3], t[4], t[5]], [t[6], t[7], t[8]]];
            const pts2 = pts3.map(w => projectPt(w[0], w[1], w[2], cx, cy, scale));
            const avgDepth = (pts2[0].depth + pts2[1].depth + pts2[2].depth) / 3;
            if (avgDepth > bestDepth) { bestDepth = avgDepth; bestIdx = nodePolys.length; }
            nodePolys.push({ n, pts2, depth: avgDepth, shade: polyNormalShade(pts3), hasCorner: false });
          }
          if (bestIdx >= 0) nodePolys[bestIdx].hasCorner = true;
          for (const p of nodePolys) allPolys.push(p);
        } else if (n.boxes && n.boxes.length > 0) {
          for (let bi = 0; bi < n.boxes.length; bi++) {
            const b = n.boxes[bi];
            emitBoxPolys(n, b.cx, b.cy, b.cz, b.sx, b.sy, b.sz, b.qx, b.qy, b.qz, b.qw);
          }
        } else {
          emitBoxPolys(n, n.x, n.y, n.z, n.sx, n.sy, n.sz, 0, 0, 0, 1);
        }
      }

      allPolys.sort((a, b) => a.depth - b.depth);
      hitPolys = allPolys;

      for (const poly of allPolys) {
        const { n, pts2, shade, hasCorner } = poly;
        const baseHex = MATERIAL_COLORS[n.mat] || MATERIAL_COLORS.Wood;
        const isSel = n.id === selectedId;
        const isHov = n.id === hoveredId;

        ctx.beginPath();
        pts2.forEach((p, k) => { if (k === 0) ctx.moveTo(p.sx, p.sy); else ctx.lineTo(p.sx, p.sy); });
        ctx.closePath();
        ctx.fillStyle = shadeHex(baseHex, shade);
        ctx.globalAlpha = n.mat === 'Crystal' ? 0.48 : 1.0;
        ctx.fill();
        ctx.globalAlpha = 1.0;
        ctx.strokeStyle = isSel ? '#e879f9' : isHov ? '#ffffff' : 'rgba(15,19,24,0.65)';
        ctx.lineWidth = isSel ? 2.0 : isHov ? 1.6 : 0.7;
        ctx.stroke();

        if (hasCorner && pts2.length >= 3) {
          const v0 = pts2[0], v1 = pts2[1], v2 = pts2[pts2.length - 1];
          ctx.beginPath();
          ctx.moveTo(v0.sx, v0.sy);
          ctx.lineTo(v0.sx + (v1.sx - v0.sx) * 0.24, v0.sy + (v1.sy - v0.sy) * 0.24);
          ctx.lineTo(v0.sx + (v2.sx - v0.sx) * 0.24, v0.sy + (v2.sy - v0.sy) * 0.24);
          ctx.closePath();
          ctx.fillStyle = tempColor(n.temp + outdoorTemp);
          ctx.fill();
        }
      }

      for (const f of rep.fires) {
        const p = projectPt(f.x, f.y, f.z, cx, cy, scale);
        ctx.beginPath();
        ctx.arc(p.sx, p.sy, 7, 0, Math.PI * 2);
        ctx.fillStyle = f.isActive ? '#ff7b00' : '#6e7681';
        ctx.fill();
        ctx.strokeStyle = '#ffd166';
        ctx.lineWidth = 2;
        ctx.stroke();
      }

      // Corner HUD showing temperature
      const activeNode = (hoveredId !== null ? rep.nodes.find(x => x.id === hoveredId) : null) ||
                         (selectedId !== null ? rep.nodes.find(x => x.id === selectedId) : null);
      const hudTitle = activeNode ? `${activeNode.name} [${activeNode.mat}]` : 'Build Equilibrium';
      const hudTemp = activeNode ? (activeNode.temp + outdoorTemp).toFixed(1) + ' °C' : (rep.eqAvg + outdoorTemp).toFixed(1) + ' °C avg';
      const hudColor = tempColor(activeNode ? activeNode.temp + outdoorTemp : rep.eqAvg + outdoorTemp);

      ctx.fillStyle = 'rgba(15, 19, 24, 0.88)';
      ctx.strokeStyle = '#2c3746';
      ctx.lineWidth = 1;
      ctx.fillRect(10, 10, 210, 44);
      ctx.strokeRect(10, 10, 210, 44);
      ctx.fillStyle = '#8b9bb0';
      ctx.font = '11px sans-serif';
      ctx.textAlign = 'left';
      ctx.fillText(hudTitle, 18, 26);
      ctx.fillStyle = hudColor;
      ctx.font = 'bold 14px monospace';
      ctx.fillText(hudTemp, 18, 45);
    }

    function niceTimeStepMin(totalMin) {
      const candidates = [1, 2, 5, 10, 15, 20, 30, 60, 120, 240];
      for (const c of candidates) {
        if (totalMin / c <= 8) return c;
      }
      return 240;
    }

    function drawCurve(rep) {
      const canvas = document.getElementById('curveCanvas');
      const ctx = canvas.getContext('2d');
      ctx.clearRect(0, 0, canvas.width, canvas.height);

      const padL = 52, padR = 98, padT = 18, padB = 42;
      const cw = canvas.width - padL - padR, ch = canvas.height - padT - padB;
      const pts = rep.series;
      if (!pts.length) return;

      const selNode = selectedId !== null ? rep.nodes.find(n => n.id === selectedId) : null;
      const maxT = pts[pts.length - 1].t || 1;
      let minY = outdoorTemp, maxY = outdoorTemp + rep.eqMax;
      for (const p of pts) {
        minY = Math.min(minY, p.min + outdoorTemp);
        maxY = Math.max(maxY, p.max + outdoorTemp);
      }
      if (selNode && selNode.series) {
        for (const v of selNode.series) {
          minY = Math.min(minY, v + outdoorTemp);
          maxY = Math.max(maxY, v + outdoorTemp);
        }
      }
      minY = Math.floor((minY - 3) / 2) * 2;
      maxY = Math.ceil((maxY + 3) / 2) * 2;

      const xOf = t => padL + (t / maxT) * cw;
      const yOf = v => padT + ch - ((v - minY) / Math.max(1, maxY - minY)) * ch;

      // Bright, solid (no alpha) horizontal bands
      ctx.font = 'bold 10px sans-serif';
      for (const band of THERMAL_BANDS) {
        const bMin = Math.max(minY, band.min);
        const bMax = Math.min(maxY, band.max);
        if (bMax <= bMin) continue;
        const yTop = yOf(bMax), yBot = yOf(bMin);
        ctx.fillStyle = band.color;
        ctx.fillRect(padL, yTop, cw, yBot - yTop);
        if (yBot - yTop >= 12) {
          ctx.fillStyle = '#cbd5e1';
          ctx.textAlign = 'left';
          ctx.fillText(band.label, padL + cw + 6, (yTop + yBot) * 0.5 + 3);
        }
      }

      // Y-axis tick lines ONLY at band intersections
      ctx.strokeStyle = 'rgba(15, 23, 42, 0.45)';
      ctx.lineWidth = 1;
      ctx.font = '11px monospace';
      ctx.textAlign = 'right';
      for (const bVal of BAND_BOUNDARIES) {
        if (bVal < minY || bVal > maxY) continue;
        const y = yOf(bVal);
        ctx.beginPath(); ctx.moveTo(padL, y); ctx.lineTo(padL + cw, y); ctx.stroke();
        ctx.fillStyle = '#cbd5e1';
        ctx.fillText(bVal + '°', padL - 6, y + 4);
      }

      // Clean X-axis ticks in minutes
      const totalMin = maxT / 60;
      const xStepMin = niceTimeStepMin(totalMin);
      ctx.textAlign = 'center';
      ctx.strokeStyle = 'rgba(15, 23, 42, 0.22)';
      for (let m = 0; m <= totalMin; m += xStepMin) {
        const x = xOf(m * 60);
        ctx.beginPath(); ctx.moveTo(x, padT); ctx.lineTo(x, padT + ch); ctx.stroke();
        ctx.fillStyle = '#cbd5e1';
        ctx.fillText(Math.round(m) + 'm', x, padT + ch + 16);
      }

      // Equilibrium horizontal line
      const eqY = yOf(rep.eqAvg + outdoorTemp);
      ctx.strokeStyle = '#d946ef';
      ctx.lineWidth = 1.6;
      ctx.setLineDash([6, 4]);
      ctx.beginPath(); ctx.moveTo(padL, eqY); ctx.lineTo(padL + cw, eqY); ctx.stroke();
      ctx.setLineDash([]);
      ctx.fillStyle = '#701a75';
      ctx.font = 'bold 10px monospace';
      ctx.textAlign = 'left';
      ctx.fillText(`Eq ${(rep.eqAvg + outdoorTemp).toFixed(1)}°C`, padL + 6, eqY - 4);

      // Fire Off vertical marker
      if (rep.fireOffSec > 0 && rep.fireOffSec < maxT) {
        const fx = xOf(rep.fireOffSec);
        ctx.strokeStyle = '#334155';
        ctx.setLineDash([4, 4]);
        ctx.beginPath(); ctx.moveTo(fx, padT); ctx.lineTo(fx, padT + ch); ctx.stroke();
        ctx.setLineDash([]);
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 10px sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText('Fire Off', fx, padT + 12);
      }

      function strokeLine(getVal, color, width, dash = []) {
        ctx.save();
        ctx.strokeStyle = 'rgba(255,255,255,0.75)';
        ctx.lineWidth = width + 2;
        ctx.setLineDash(dash);
        ctx.beginPath();
        pts.forEach((p, i) => { const x = xOf(p.t), y = yOf(getVal(p, i)); if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y); });
        ctx.stroke();

        ctx.strokeStyle = color;
        ctx.lineWidth = width;
        ctx.beginPath();
        pts.forEach((p, i) => { const x = xOf(p.t), y = yOf(getVal(p, i)); if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y); });
        ctx.stroke();
        ctx.restore();
      }

      // Min, Max, Avg curves
      strokeLine(p => p.min + outdoorTemp, '#1d4ed8', 1.8, [4, 3]);
      strokeLine(p => p.max + outdoorTemp, '#b91c1c', 1.8, [4, 3]);
      strokeLine(p => p.avg + outdoorTemp, '#111827', 2.6, []);

      // Selected piece curve
      if (selNode && selNode.series && selNode.series.length === pts.length) {
        strokeLine((_, i) => selNode.series[i] + outdoorTemp, '#a21caf', 2.6, []);
      }

      // Axis titles
      ctx.fillStyle = '#cbd5e1';
      ctx.font = '11px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('Elapsed Time (min)', padL + cw / 2, canvas.height - 6);
      ctx.save();
      ctx.translate(14, padT + ch / 2);
      ctx.rotate(-Math.PI / 2);
      ctx.fillText('Temperature (°C)', 0, 0);
      ctx.restore();
    }

    function updatePieceSelectionUI(rep) {
      const selNode = selectedId !== null ? rep.nodes.find(n => n.id === selectedId) : null;
      const badge = document.getElementById('selectedPieceBadge');
      const legItem = document.getElementById('pieceLegendItem');
      const legText = document.getElementById('pieceLegendText');
      if (selNode) {
        badge.textContent = `Piece: ${selNode.name} [${selNode.mat}] (${(selNode.temp + outdoorTemp).toFixed(1)}°C)`;
        legItem.style.display = 'inline-flex';
        legText.textContent = `${selNode.name} (${(selNode.temp + outdoorTemp).toFixed(1)}°C)`;
      } else {
        badge.textContent = '';
        legItem.style.display = 'none';
      }
    }

    function render() {
      const rep = currentReport();
      const pct = rep.totalFireWatts > 0 ? Math.round((rep.totalAbsorbedWatts / rep.totalFireWatts) * 100) : 0;
      document.getElementById('kPower').textContent = `${Math.round(rep.totalAbsorbedWatts)} / ${Math.round(rep.totalFireWatts)} W`;
      document.getElementById('kPowerSub').textContent = `${pct}% captured | ${rep.nodeCount} pieces, ${rep.edgeCount} edges`;

      document.getElementById('kAvg').textContent = (rep.eqAvg + outdoorTemp).toFixed(1) + ' °C';
      document.getElementById('kRange').textContent = `Min ${(rep.eqMin + outdoorTemp).toFixed(1)}° / Max ${(rep.eqMax + outdoorTemp).toFixed(1)}°`;

      document.getElementById('kDelta').textContent = '+' + rep.eqStruct.toFixed(1) + ' °C';
      document.getElementById('kAmbientSub').textContent = `Outdoor Ambient: ${outdoorTemp.toFixed(1)} °C`;

      const timeEqEl = document.getElementById('kTimeEq');
      if (rep.reachedEq) {
        timeEqEl.textContent = `${(rep.timeToEqSec / 60).toFixed(1)} min`;
        timeEqEl.style.color = '';
      } else {
        timeEqEl.textContent = `> ${(rep.timeToEqSec / 60).toFixed(0)}m (Cap)`;
        timeEqEl.style.color = '#f59e0b';
      }
      document.getElementById('kFireOffSub').textContent = `Fire Off at ${(rep.fireOffSec / 60).toFixed(1)} min`;

      updatePieceSelectionUI(rep);
      drawStructure(rep);
      drawCurve(rep);

      const tbody = document.getElementById('buildsTableBody');
      tbody.innerHTML = '';
      for (const r of REPORTS) {
        const tr = document.createElement('tr');
        if (r.buildName === rep.buildName) tr.className = 'selected';
        const eqT = r.eqAvg + outdoorTemp;
        tr.innerHTML = `
          <td>${r.buildName}</td>
          <td style="font-family:var(--mono);color:var(--muted)">${r.nodeCount} / ${r.edgeCount}</td>
          <td style="font-family:var(--mono)">${Math.round(r.totalAbsorbedWatts)} / ${Math.round(r.totalFireWatts)} W</td>
          <td style="font-family:var(--mono);color:#f0883e">+${r.eqStruct.toFixed(1)} °C</td>
          <td style="font-family:var(--mono);font-weight:700;color:${tempColor(eqT)}">${eqT.toFixed(1)} °C</td>
          <td style="font-family:var(--mono);color:var(--muted)">${(r.eqMin + outdoorTemp).toFixed(1)}° / ${(r.eqMax + outdoorTemp).toFixed(1)}°</td>
          <td style="font-family:var(--mono);color:${r.reachedEq ? 'var(--text)' : '#f59e0b'}">${r.reachedEq ? (r.timeToEqSec / 60).toFixed(1) + ' min' : '> ' + (r.timeToEqSec / 60).toFixed(0) + 'm (Cap)'}</td>
        `;
        tr.addEventListener('click', () => {
          buildSel.value = r.buildName;
          selectedId = null;
          render();
        });
        tbody.appendChild(tr);
      }
    }

    buildSel.addEventListener('change', () => { selectedId = null; render(); });
    document.getElementById('biomePreset').addEventListener('change', e => {
      outdoorTemp = parseFloat(e.target.value) || 0;
      document.getElementById('outdoorInput').value = outdoorTemp;
      render();
    });
    document.getElementById('outdoorInput').addEventListener('input', e => {
      outdoorTemp = parseFloat(e.target.value) || 0;
      render();
    });

    ['v3d', 'vPlan', 'vSide'].forEach(id => {
      document.getElementById(id).addEventListener('click', e => {
        viewMode = id === 'v3d' ? '3d' : id === 'vPlan' ? 'plan' : 'side';
        ['v3d', 'vPlan', 'vSide'].forEach(x => document.getElementById(x).classList.remove('active'));
        e.target.classList.add('active');
        drawStructure(currentReport());
      });
    });
    document.getElementById('btnHideRoof').addEventListener('click', e => {
      hideRoof = !hideRoof;
      e.target.classList.toggle('active', hideRoof);
      drawStructure(currentReport());
    });

    const sc = document.getElementById('structCanvas');
    sc.addEventListener('mousedown', e => { dragging = true; movedDuringDrag = false; lastX = e.clientX; lastY = e.clientY; });
    window.addEventListener('mouseup', () => dragging = false);
    window.addEventListener('mousemove', e => {
      if (dragging && viewMode === '3d') {
        if (Math.abs(e.clientX - lastX) > 2 || Math.abs(e.clientY - lastY) > 2) movedDuringDrag = true;
        yaw += (e.clientX - lastX) * 0.01;
        pitch = Math.max(-1.2, Math.min(1.2, pitch + (e.clientY - lastY) * 0.01));
        lastX = e.clientX; lastY = e.clientY;
        drawStructure(currentReport());
      }
    });

    function pointInPoly(px, py, pts2) {
      let inside = false;
      for (let i = 0, j = pts2.length - 1; i < pts2.length; j = i++) {
        const xi = pts2[i].sx, yi = pts2[i].sy;
        const xj = pts2[j].sx, yj = pts2[j].sy;
        if (((yi > py) !== (yj > py)) && (px < (xj - xi) * (py - yi) / ((yj - yi) || 1e-6) + xi)) {
          inside = !inside;
        }
      }
      return inside;
    }

    function hitTest(e) {
      const rect = sc.getBoundingClientRect();
      const mx = (e.clientX - rect.left) * (sc.width / rect.width);
      const my = (e.clientY - rect.top) * (sc.height / rect.height);
      for (let i = hitPolys.length - 1; i >= 0; i--) {
        if (pointInPoly(mx, my, hitPolys[i].pts2)) return hitPolys[i].n;
      }
      return null;
    }

    sc.addEventListener('mousemove', e => {
      if (dragging) return;
      const found = hitTest(e);
      hoveredId = found ? found.id : null;
      if (found) {
        document.getElementById('pieceInspector').innerHTML =
          `<span>${found.name} [${found.mat}] | T_eq: ${(found.temp + outdoorTemp).toFixed(2)}°C | Flux: ${found.flux.toFixed(1)}W | EffAirLoss: ${found.effAirLoss.toFixed(3)} W/°C | Cover: ${(found.cover * 100).toFixed(0)}%</span>`;
      }
      drawStructure(currentReport());
    });

    sc.addEventListener('click', e => {
      if (movedDuringDrag) return;
      const found = hitTest(e);
      if (found) {
        selectedId = (selectedId === found.id) ? null : found.id;
        const rep = currentReport();
        updatePieceSelectionUI(rep);
        drawStructure(rep);
        drawCurve(rep);
      }
    });

    render();
  </script>
</body>
</html>
""";
}
