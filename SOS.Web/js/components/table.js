export function renderTable(container, { columns = [], rows = [] } = {}) {
  container.replaceChildren();
  if (rows.length === 0) {
    const empty = document.createElement("p");
    empty.className = "empty-state";
    empty.textContent = "No records found.";
    container.append(empty);
    return null;
  }

  const normalizedColumns = columns.map((column) => (
    typeof column === "string"
      ? { key: column, label: column }
      : column
  ));
  const wrapper = document.createElement("div");
  wrapper.className = "table-scroll";
  const table = document.createElement("table");
  table.className = "data-table";
  table.dataset.columns = normalizedColumns.map((column) => column.key).join(",");
  table.dataset.rowCount = String(rows.length);

  const head = document.createElement("thead");
  const headRow = document.createElement("tr");
  normalizedColumns.forEach((column) => {
    const heading = document.createElement("th");
    heading.scope = "col";
    heading.textContent = column.label;
    headRow.append(heading);
  });
  head.append(headRow);

  const body = document.createElement("tbody");
  rows.forEach((row) => {
    const tableRow = document.createElement("tr");
    normalizedColumns.forEach((column) => {
      const cell = document.createElement("td");
      if (column.render) {
        column.render(row, cell);
      } else {
        cell.textContent = String(row[column.key] ?? "—");
      }
      tableRow.append(cell);
    });
    body.append(tableRow);
  });

  table.append(head, body);
  wrapper.append(table);
  container.append(wrapper);
  return table;
}
