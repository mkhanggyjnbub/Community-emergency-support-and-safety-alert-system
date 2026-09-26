export function renderTable(container, { columns = [], rows = [] } = {}) {
  container.replaceChildren();
  const table = document.createElement("table");
  table.dataset.columns = columns.join(",");
  table.dataset.rowCount = String(rows.length);
  container.append(table);
  return table;
}
