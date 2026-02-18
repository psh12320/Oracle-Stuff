const state = {
  reports: [],
  selectedReport: null,
  requestId: 0
};

const menuGrid = document.getElementById("menu-grid");
const detailPanel = document.getElementById("detail-panel");
const statusText = document.getElementById("status-text");

const SQL_BREAKPOINTS = [
  "SELECT",
  "FROM",
  "WHERE",
  "GROUP BY",
  "ORDER BY",
  "HAVING",
  "INNER JOIN",
  "LEFT JOIN",
  "RIGHT JOIN",
  "FULL JOIN",
  "UNION",
  "UNION ALL",
  "ON",
  "AND",
  "OR",
  "FETCH",
  "VALUES",
  "INSERT INTO",
  "UPDATE",
  "DELETE"
];

async function loadReports() {
  try {
    const response = await fetch("/api/report-configurations");
    if (!response.ok) {
      throw new Error(`HTTP ${response.status}`);
    }

    state.reports = await response.json();
    renderMenus();
    statusText.textContent = `${state.reports.length} report configurations loaded. Click a report to run its SQL and view output.`;
  } catch (error) {
    statusText.textContent = "Could not load report configurations.";
    menuGrid.innerHTML = `<p>Request failed: ${escapeHtml(error.message)}</p>`;
  }
}

function renderMenus() {
  menuGrid.innerHTML = "";
  const grouped = groupByMenuNumber(state.reports);

  if (grouped.length === 0) {
    menuGrid.innerHTML = "<p>No report configurations found.</p>";
    renderDetail(null);
    return;
  }

  for (const group of grouped) {
    const column = document.createElement("article");
    column.className = "menu-column";

    const title = document.createElement("h3");
    title.className = "menu-title";
    title.textContent = group.menuNumber;

    const list = document.createElement("ul");
    list.className = "report-list";

    for (const report of group.reports) {
      const item = document.createElement("li");
      const button = document.createElement("button");
      button.type = "button";
      button.className = "report-button";
      button.dataset.menuNumber = report.menuNumber || "";
      button.dataset.reportCode = report.reportCode || "";
      button.textContent = report.reportName;
      button.addEventListener("click", async () => {
        await handleReportClick(report);
      });

      item.appendChild(button);
      list.appendChild(item);
    }

    column.appendChild(title);
    column.appendChild(list);
    menuGrid.appendChild(column);
  }
}

function groupByMenuNumber(reports) {
  const groupedMap = new Map();

  for (const report of reports) {
    const menuNumber = report.menuNumber || "(No Menu)";

    if (!groupedMap.has(menuNumber)) {
      groupedMap.set(menuNumber, []);
    }

    groupedMap.get(menuNumber).push(report);
  }

  const sortedMenus = Array.from(groupedMap.keys()).sort((left, right) => left.localeCompare(right, undefined, { numeric: true }));

  return sortedMenus.map((menuNumber) => {
    const menuReports = groupedMap.get(menuNumber).slice().sort((left, right) => left.reportName.localeCompare(right.reportName));
    return {
      menuNumber,
      reports: menuReports
    };
  });
}

function refreshActiveButtons() {
  const buttons = document.querySelectorAll(".report-button");
  buttons.forEach((button) => button.classList.remove("active"));

  if (!state.selectedReport) {
    return;
  }

  buttons.forEach((button) => {
    const sameMenu = button.dataset.menuNumber === (state.selectedReport.menuNumber || "");
    const sameCode = button.dataset.reportCode === (state.selectedReport.reportCode || "");

    if (sameMenu && sameCode) {
      button.classList.add("active");
    }
  });
}

async function handleReportClick(report) {
  state.selectedReport = report;
  const requestId = ++state.requestId;
  refreshActiveButtons();
  renderLoading(report);

  try {
    const result = await loadReportOutput(report.menuNumber, report.reportCode);

    if (requestId !== state.requestId) {
      return;
    }

    renderDetail(result);
  } catch (error) {
    if (requestId !== state.requestId) {
      return;
    }

    renderExecutionError(report, error.message);
  }
}

async function loadReportOutput(menuNumber, reportCode) {
  const params = new URLSearchParams({
    menuNumber: menuNumber || "",
    reportCode: reportCode || ""
  });

  const response = await fetch(`/api/report-configurations/result?${params.toString()}`);
  const payload = await tryReadJson(response);

  if (!response.ok) {
    const message = payload?.message || payload?.title || `HTTP ${response.status}`;
    throw new Error(message);
  }

  return payload;
}

function renderLoading(report) {
  detailPanel.className = "detail-panel";
  detailPanel.innerHTML = `
    <div class="detail-grid">
      <p class="detail-label">Menu Number</p>
      <p class="detail-value">${escapeHtml(report.menuNumber)}</p>
      <p class="detail-label">Report Code</p>
      <p class="detail-value">${escapeHtml(report.reportCode)}</p>
      <p class="detail-label">Report Name</p>
      <p class="detail-value">${escapeHtml(report.reportName)}</p>
    </div>
    <p class="loading-text">Executing SQL and loading query output...</p>
  `;
}

function renderDetail(result) {
  if (!result) {
    detailPanel.className = "detail-panel detail-panel-empty";
    detailPanel.innerHTML = "<p>Select a report name above to view its details.</p>";
    return;
  }

  const columns = Array.isArray(result.columns) ? result.columns : [];
  const rows = Array.isArray(result.rows) ? result.rows : [];

  detailPanel.className = "detail-panel";
  detailPanel.innerHTML = `
    <div class="detail-grid">
      <p class="detail-label">Menu Number</p>
      <p class="detail-value">${escapeHtml(result.menuNumber)}</p>
      <p class="detail-label">Report Code</p>
      <p class="detail-value">${escapeHtml(result.reportCode)}</p>
      <p class="detail-label">Report Name</p>
      <p class="detail-value">${escapeHtml(result.reportName)}</p>
    </div>
    <p class="query-label">Executed SQL</p>
    <pre class="query-box">${escapeHtml(formatSql(result.query || ""))}</pre>
    <div class="result-heading">
      <p class="query-label">Output Rows (${rows.length})</p>
      ${result.truncated ? `<p class="result-note">Showing first ${escapeHtml(result.maxRows)} rows.</p>` : ""}
    </div>
    ${renderResultTable(columns, rows)}
  `;
}

function renderExecutionError(report, message) {
  detailPanel.className = "detail-panel";
  detailPanel.innerHTML = `
    <div class="detail-grid">
      <p class="detail-label">Menu Number</p>
      <p class="detail-value">${escapeHtml(report.menuNumber)}</p>
      <p class="detail-label">Report Code</p>
      <p class="detail-value">${escapeHtml(report.reportCode)}</p>
      <p class="detail-label">Report Name</p>
      <p class="detail-value">${escapeHtml(report.reportName)}</p>
    </div>
    <p class="error-text">Query execution failed: ${escapeHtml(message)}</p>
  `;
}

function renderResultTable(columns, rows) {
  if (columns.length === 0) {
    return "<p class='empty-result'>Query executed, but no columns were returned.</p>";
  }

  const headerHtml = columns.map((columnName) => `<th>${escapeHtml(columnName)}</th>`).join("");

  let bodyHtml = rows
    .map((row) => {
      const cells = row.map((value) => `<td>${escapeHtml(value)}</td>`).join("");
      return `<tr>${cells}</tr>`;
    })
    .join("");

  if (!bodyHtml) {
    bodyHtml = `<tr><td class="empty-cell" colspan="${columns.length}">No rows returned.</td></tr>`;
  }

  return `
    <div class="result-table-wrap">
      <table class="result-table">
        <thead>
          <tr>${headerHtml}</tr>
        </thead>
        <tbody>
          ${bodyHtml}
        </tbody>
      </table>
    </div>
  `;
}

function formatSql(sql) {
  let formatted = (sql || "").trim().replace(/\s+/g, " ");

  for (const keyword of SQL_BREAKPOINTS) {
    const pattern = new RegExp(`\\b${keyword.replace(" ", "\\s+")}\\b`, "gi");
    formatted = formatted.replace(pattern, `\n${keyword}`);
  }

  formatted = formatted.replace(/\n(AND|OR)\b/g, "\n  $1");
  formatted = formatted.replace(/\n(ON)\b/g, "\n  $1");

  return formatted.trim();
}

function escapeHtml(value) {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#39;");
}

async function tryReadJson(response) {
  try {
    return await response.json();
  } catch {
    return null;
  }
}

loadReports();
