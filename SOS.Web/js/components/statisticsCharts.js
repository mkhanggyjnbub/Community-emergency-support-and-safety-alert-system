const ns = 'http://www.w3.org/2000/svg';
function svgNode(tag, attributes = {}, text) {
  const el = document.createElementNS(ns, tag);
  for (const [key, value] of Object.entries(attributes)) el.setAttribute(key, value);
  if (text != null) el.textContent = text;
  return el;
}
export function createTrendChart(points, { compact = false, label = 'Daily count' } = {}) {
  const svg = svgNode('svg', { viewBox: compact ? '0 0 500 100' : '0 0 760 235', role: 'img', 'aria-label': label, class: compact ? 'stats-sparkline' : 'stats-trend' });
  svg.append(svgNode('title', {}, label));
  if (!points?.length) { svg.append(svgNode('text', { x: 35, y: 60 }, 'No data')); return svg; }
  const width = compact ? 500 : 760, height = compact ? 100 : 235;
  const left = compact ? 4 : 42, right = width - 12, top = 15, bottom = height - (compact ? 5 : 36);
  const max = Math.max(1, ...points.map(p => p.count));
  if (!compact) for (let i = 0; i <= Math.min(3, max); i++) {
    const value = Math.ceil(max * i / Math.min(3, max)), y = bottom - value / max * (bottom - top);
    svg.append(svgNode('line', { x1: left, x2: right, y1: y, y2: y, class: 'stats-gridline' }), svgNode('text', { x: left - 8, y: y + 4, 'text-anchor': 'end', class: 'stats-axis' }, String(Math.round(value))));
  }
  const coordinates = points.map((p, i) => [left + (points.length === 1 ? .5 : i / (points.length - 1)) * (right - left), bottom - p.count / max * (bottom - top)]);
  const path = coordinates.map(([x, y], i) => `${i ? 'L' : 'M'}${x.toFixed(2)},${y.toFixed(2)}`).join(' ');
  svg.append(svgNode('path', { d: `${path} L${coordinates.at(-1)[0]},${bottom} L${coordinates[0][0]},${bottom} Z`, class: 'stats-area' }), svgNode('path', { d: path, class: 'stats-line', 'vector-effect': 'non-scaling-stroke' }));
  for (let i = 0; i < coordinates.length; i++) {
    const [x, y] = coordinates[i], p = points[i];
    const circle = svgNode('circle', { cx: x, cy: y, r: compact ? 2 : 3.5, class: 'stats-dot' });
    circle.append(svgNode('title', {}, `${p.date}: ${p.count}`)); svg.append(circle);
  }
  if (!compact) for (const i of new Set([0, Math.floor((points.length - 1) / 2), points.length - 1])) {
    svg.append(svgNode('text', { x: coordinates[i][0], y: height - 9, 'text-anchor': i === 0 ? 'start' : i === points.length - 1 ? 'end' : 'middle', class: 'stats-axis' }, points[i].date));
  }
  return svg;
}
export function createDistribution(buckets) {
  const box = document.createElement('div'); box.className = 'stats-bars';
  const max = Math.max(1, ...buckets.map(b => b.count));
  for (const bucket of buckets) {
    const row = document.createElement('div'); row.className = 'stats-bar-row';
    const label = document.createElement('span'); label.textContent = bucket.label;
    const count = document.createElement('strong'); count.textContent = bucket.count.toLocaleString();
    const track = document.createElement('div'); track.className = 'stats-bar-track';
    const fill = document.createElement('span'); fill.style.width = `${bucket.count / max * 100}%`; track.append(fill);
    row.append(label, count, track); box.append(row);
  }
  if (!buckets.length) { const empty = document.createElement('p'); empty.textContent = 'No data for this period.'; empty.className = 'stats-muted'; box.append(empty); }
  return box;
}
