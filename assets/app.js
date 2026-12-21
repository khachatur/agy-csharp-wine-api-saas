(() => {
  "use strict";

  const KEY_STORAGE = "vinobase_api_key";
  const URL_STORAGE = "vinobase_api_base_url";
  const DEFAULT_BASE_URL = normalizeBaseUrl(window.VINOBASE_CONFIG?.API_BASE_URL) || "http://localhost:3000";

  const state = {
    baseUrl: resolveInitialBaseUrl(),
    apiKey: readStorage(KEY_STORAGE) || "",
    offset: 0,
    limit: 12,
    total: 0,
    viewMode: "cards",
    lastData: null,
    retryTimerId: null,
    referenceLoadedFor: ""
  };

  const els = {
    healthBadge: document.getElementById("health-badge"),
    healthLabel: document.getElementById("health-label"),
    openapiLinks: document.querySelectorAll("[data-openapi-link]"),
    baseUrlDisplays: document.querySelectorAll("[data-api-base]"),

    // Server override controls
    serverUrlInput: document.getElementById("server-url-input"),
    saveServerBtn: document.getElementById("save-server-btn"),
    resetServerBtn: document.getElementById("reset-server-btn"),
    serverMessage: document.getElementById("server-message"),

    // Quick start snippets
    codeCurl: document.getElementById("code-curl"),
    codePs: document.getElementById("code-ps"),
    codeJs: document.getElementById("code-js"),
    copySnippetBtn: document.getElementById("copy-snippet-btn"),

    // Signup
    signupForm: document.getElementById("signup-form"),
    signupEmail: document.getElementById("signup-email"),
    signupTier: document.getElementById("signup-tier"),
    signupSubmit: document.getElementById("signup-submit"),
    signupAlert: document.getElementById("signup-alert"),
    keyRevealBox: document.getElementById("key-reveal-box"),
    keyRevealValue: document.getElementById("key-reveal-value"),
    copyRevealKeyBtn: document.getElementById("copy-reveal-key-btn"),

    // Explorer controls
    apiKeyInput: document.getElementById("api-key-input"),
    toggleKeyVisibilityBtn: document.getElementById("toggle-key-visibility"),
    useKeyBtn: document.getElementById("use-key-btn"),
    clearKeyBtn: document.getElementById("clear-key-btn"),
    filterForm: document.getElementById("filter-form"),
    searchInput: document.getElementById("search-input"),
    regionSelect: document.getElementById("region-select"),
    varietySelect: document.getElementById("variety-select"),
    minRatingInput: document.getElementById("min-rating-input"),
    maxRatingInput: document.getElementById("max-rating-input"),
    limitSelect: document.getElementById("limit-select"),
    queryBtn: document.getElementById("query-btn"),
    resetFiltersBtn: document.getElementById("reset-filters-btn"),
    searchModeNote: document.getElementById("search-mode-note"),
    explorerAlert: document.getElementById("explorer-alert"),

    // Inspector & view toggle
    requestBar: document.getElementById("request-bar"),
    requestMethod: document.getElementById("request-method"),
    requestUrl: document.getElementById("request-url"),
    requestStatus: document.getElementById("request-status"),
    requestTime: document.getElementById("request-time"),
    resultsSummary: document.getElementById("results-summary"),
    viewCardsBtn: document.getElementById("view-cards-btn"),
    viewJsonBtn: document.getElementById("view-json-btn"),
    wineGrid: document.getElementById("wine-grid"),
    rawJsonWrap: document.getElementById("raw-json-wrap"),
    rawJsonOutput: document.getElementById("raw-json-output"),
    emptyState: document.getElementById("explorer-empty-state"),
    pagination: document.getElementById("pagination"),
    pageInfo: document.getElementById("page-info"),
    prevPageBtn: document.getElementById("prev-page-btn"),
    nextPageBtn: document.getElementById("next-page-btn")
  };

  function readStorage(key) {
    try {
      return window.localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  function writeStorage(key, value) {
    try {
      if (value) {
        window.localStorage.setItem(key, value);
      } else {
        window.localStorage.removeItem(key);
      }
    } catch {
      // Storage unavailable (private mode or restricted iframe); keep in-memory state.
    }
  }

  function normalizeBaseUrl(raw) {
    if (typeof raw !== "string") return null;
    const trimmed = raw.trim();
    if (!trimmed) return null;
    try {
      const parsed = new URL(trimmed);
      if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
        return null;
      }
      const cleanPath = parsed.pathname.replace(/\/+$/, "");
      return `${parsed.origin}${cleanPath}`;
    } catch {
      return null;
    }
  }

  function resolveInitialBaseUrl() {
    const queryOverride = new URLSearchParams(window.location.search).get("api");
    const fromQuery = normalizeBaseUrl(queryOverride);
    if (fromQuery) {
      writeStorage(URL_STORAGE, fromQuery);
      return fromQuery;
    }
    return normalizeBaseUrl(readStorage(URL_STORAGE)) || DEFAULT_BASE_URL;
  }

  function clearRetryCountdown() {
    if (state.retryTimerId !== null) {
      window.clearInterval(state.retryTimerId);
      state.retryTimerId = null;
    }
  }

  function showAlert(el, kind, message) {
    if (!el) return;
    el.className = `alert alert-${kind} mb-0 small`;
    el.textContent = message;
    el.classList.remove("d-none");
  }

  function hideAlert(el) {
    if (!el) return;
    el.classList.add("d-none");
  }

  function isMixedContentLikely() {
    return window.location.protocol === "https:" && state.baseUrl.startsWith("http://localhost");
  }

  function formatOfflineError() {
    if (isMixedContentLikely()) {
      return `Could not reach ${state.baseUrl} from this HTTPS page. Start your API locally and expose it via HTTPS (for example Cloudflare Tunnel), or open the app at http://localhost:8000.`;
    }
    return `Could not reach ${state.baseUrl}. Make sure the API is running and allows ${window.location.origin || "this origin"} in CORS.`;
  }

  function updateBaseUrlUI() {
    els.baseUrlDisplays.forEach((node) => {
      node.textContent = state.baseUrl;
    });
    els.openapiLinks.forEach((link) => {
      link.href = `${state.baseUrl}/openapi.yaml`;
    });
    if (els.serverUrlInput) {
      els.serverUrlInput.value = state.baseUrl;
    }
    updateCodeSnippets();
  }

  function updateCodeSnippets() {
    const url = state.baseUrl;
    const keyExample = state.apiKey || "wk_YOUR_API_KEY";

    if (els.codeCurl) {
      els.codeCurl.textContent =
`# 1. Sign up and get your API key (shown once)
curl -X POST ${url}/signup \\
  -H "Content-Type: application/json" \\
  -d '{"email":"you@example.com","tier":"free"}'

# 2. Filter top-rated Napa Valley wines
curl -H "x-api-key: ${keyExample}" \\
  "${url}/wines?region=Napa%20Valley%2C%20California&min_rating=95&limit=5"

# 3. Search tasting notes (supports Unicode)
curl -H "x-api-key: ${keyExample}" \\
  "${url}/wines/search?q=cherry&limit=5"`;
    }

    if (els.codePs) {
      els.codePs.textContent =
`# 1. Sign up (billing is mocked)
$signup = Invoke-RestMethod -Method Post -Uri "${url}/signup" \`
  -ContentType "application/json" -Body '{"email":"you@example.com"}'

# 2. Call protected endpoints with x-api-key
$headers = @{ "x-api-key" = $signup.api_key }
Invoke-RestMethod -Uri "${url}/wines/search?q=Bourbon" -Headers $headers
Invoke-RestMethod -Uri "${url}/regions" -Headers $headers
Invoke-RestMethod -Uri "${url}/varieties" -Headers $headers`;
    }

    if (els.codeJs) {
      els.codeJs.textContent =
`// Works directly from localhost:8000 or GitHub Pages
const res = await fetch(
  "${url}/wines/region/Ribera%20del%20Duero%2C%20Spain?limit=10",
  {
    headers: { "x-api-key": "${keyExample}" }
  }
);

if (res.status === 429) {
  console.warn(\`Retry in \${res.headers.get("Retry-After")}s\`);
} else {
  const data = await res.json();
  console.log(data.total, data.items);
}`;
    }
  }

  function setApiKey(newKey) {
    state.apiKey = newKey.trim();
    state.referenceLoadedFor = "";
    writeStorage(KEY_STORAGE, state.apiKey);
    if (els.apiKeyInput) {
      els.apiKeyInput.value = state.apiKey;
    }
    updateCodeSnippets();
  }

  async function copyText(text, button, defaultLabel) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      button.textContent = "Copied!";
    } catch {
      button.textContent = "Copy manually";
    }
    window.setTimeout(() => {
      button.textContent = defaultLabel;
    }, 1500);
  }

  async function apiFetch(path, options = {}) {
    const controller = new AbortController();
    const timeoutId = window.setTimeout(() => controller.abort(), options.timeoutMs || 10000);
    const headers = new Headers(options.headers || {});
    if (options.useAuth && state.apiKey) {
      headers.set("x-api-key", state.apiKey);
    }

    const startedAt = performance.now();
    try {
      const response = await fetch(`${state.baseUrl}${path}`, {
        ...options,
        headers,
        signal: controller.signal
      });
      const elapsedMs = Math.round(performance.now() - startedAt);
      const contentType = response.headers.get("content-type") || "";
      const data = contentType.includes("application/json")
        ? await response.json().catch(() => null)
        : null;

      if (!response.ok) {
        const err = new Error(data?.message || `Request failed with status ${response.status}.`);
        err.status = response.status;
        err.elapsedMs = elapsedMs;
        err.retryAfter = Number.parseInt(response.headers.get("Retry-After") || "", 10);
        throw err;
      }

      return { data, status: response.status, elapsedMs };
    } catch (err) {
      if (err.name === "AbortError") {
        const timeoutErr = new Error(`Request to ${state.baseUrl} timed out.`);
        timeoutErr.isNetwork = true;
        throw timeoutErr;
      }
      if (err instanceof TypeError) {
        const netErr = new Error(formatOfflineError());
        netErr.isNetwork = true;
        throw netErr;
      }
      throw err;
    } finally {
      window.clearTimeout(timeoutId);
    }
  }

  async function checkHealth() {
    els.healthBadge.className = "vb-status-pill";
    els.healthLabel.textContent = "Checking API…";
    try {
      const { data } = await apiFetch("/health", { timeoutMs: 5000 });
      if (data?.status === "ok") {
        els.healthBadge.className = "vb-status-pill is-online";
        els.healthLabel.textContent = "API Online";
        return true;
      }
      throw new Error("Unexpected health response");
    } catch {
      els.healthBadge.className = "vb-status-pill is-offline";
      els.healthLabel.textContent = "API Offline";
      return false;
    }
  }

  function populateSelect(selectEl, placeholder, items) {
    const prevValue = selectEl.value;
    selectEl.textContent = "";

    const defaultOpt = document.createElement("option");
    defaultOpt.value = "";
    defaultOpt.textContent = placeholder;
    selectEl.appendChild(defaultOpt);

    for (const item of items) {
      const opt = document.createElement("option");
      opt.value = item;
      opt.textContent = item;
      selectEl.appendChild(opt);
    }

    if (items.includes(prevValue)) {
      selectEl.value = prevValue;
    }
  }

  async function loadReferenceData() {
    const cacheKey = `${state.baseUrl}|${state.apiKey}`;
    if (!state.apiKey || state.referenceLoadedFor === cacheKey) {
      return;
    }

    try {
      const [regionsRes, varietiesRes] = await Promise.all([
        apiFetch("/regions", { useAuth: true }),
        apiFetch("/varieties", { useAuth: true })
      ]);
      populateSelect(els.regionSelect, "All regions (404)", regionsRes.data?.items || []);
      populateSelect(els.varietySelect, "All varieties", varietiesRes.data?.items || []);
      state.referenceLoadedFor = cacheKey;
    } catch {
      // Main query displays auth/network/rate-limit errors to the user.
    }
  }

  function updateRequestInspector(method, path, status, elapsedMs) {
    els.requestBar.classList.remove("d-none");
    els.requestMethod.textContent = method;
    els.requestUrl.textContent = path;
    els.requestStatus.textContent = status ? `${status}` : "ERR";
    els.requestStatus.className =
      status >= 200 && status < 300
        ? "badge bg-success-subtle text-success-emphasis"
        : status === 429
          ? "badge bg-warning-subtle text-warning-emphasis"
          : "badge bg-danger-subtle text-danger-emphasis";
    els.requestTime.textContent = typeof elapsedMs === "number" ? `${elapsedMs} ms` : "—";
  }

  function renderLoadingSkeletons() {
    els.emptyState.classList.add("d-none");
    els.rawJsonWrap.classList.add("d-none");
    els.pagination.classList.add("d-none");
    els.wineGrid.classList.remove("d-none");
    els.wineGrid.textContent = "";

    for (let i = 0; i < 6; i += 1) {
      const col = document.createElement("div");
      col.className = "col-md-6 col-lg-4";

      const card = document.createElement("div");
      card.className = "vb-wine-card";

      const titleSkel = document.createElement("div");
      titleSkel.className = "vb-skeleton";
      titleSkel.style.height = "20px";
      titleSkel.style.width = "82%";

      const chipSkel = document.createElement("div");
      chipSkel.className = "vb-skeleton";
      chipSkel.style.height = "16px";
      chipSkel.style.width = "55%";

      const notesSkel = document.createElement("div");
      notesSkel.className = "vb-skeleton";
      notesSkel.style.height = "56px";
      notesSkel.style.width = "100%";

      card.append(titleSkel, chipSkel, notesSkel);
      col.appendChild(card);
      els.wineGrid.appendChild(col);
    }
  }

  function getScoreClass(rating) {
    if (rating >= 95) return "vb-score-badge vb-score-exceptional";
    if (rating >= 90) return "vb-score-badge vb-score-outstanding";
    return "vb-score-badge vb-score-recommended";
  }

  function applyViewMode() {
    const isCards = state.viewMode === "cards";
    els.viewCardsBtn.classList.toggle("active", isCards);
    els.viewJsonBtn.classList.toggle("active", !isCards);

    if (!state.lastData) {
      return;
    }

    if (isCards) {
      els.rawJsonWrap.classList.add("d-none");
      els.wineGrid.classList.remove("d-none");
    } else {
      els.wineGrid.classList.add("d-none");
      els.rawJsonWrap.classList.remove("d-none");
      els.rawJsonOutput.textContent = JSON.stringify(state.lastData, null, 2);
    }
  }

  function renderWines(data) {
    state.lastData = data;
    const items = data?.items || [];
    state.total = data?.total || 0;
    state.limit = data?.limit || state.limit;
    state.offset = data?.offset || 0;

    els.emptyState.classList.add("d-none");
    els.wineGrid.textContent = "";

    if (items.length === 0) {
      els.resultsSummary.textContent = "0 matching wines";
      els.pagination.classList.add("d-none");
      els.rawJsonOutput.textContent = JSON.stringify(data, null, 2);
      if (state.viewMode === "cards") {
        els.wineGrid.classList.add("d-none");
        els.rawJsonWrap.classList.add("d-none");
        showAlert(els.explorerAlert, "info", "No wines matched your filters. Try broadening your rating range or clearing the search.");
      } else {
        applyViewMode();
      }
      return;
    }

    const start = state.offset + 1;
    const end = state.offset + items.length;
    els.resultsSummary.textContent = `Showing ${start}–${end} of ${state.total.toLocaleString()} wines`;

    for (const wine of items) {
      const col = document.createElement("div");
      col.className = "col-md-6 col-lg-4";

      const card = document.createElement("article");
      card.className = "vb-wine-card";

      const top = document.createElement("div");
      top.className = "d-flex justify-content-between align-items-start gap-2";

      const title = document.createElement("h3");
      title.className = "vb-wine-title";
      title.textContent = wine.name;

      const score = document.createElement("span");
      score.className = getScoreClass(Number(wine.rating));
      score.textContent = `${wine.rating}`;

      top.append(title, score);

      const meta = document.createElement("div");
      meta.className = "d-flex flex-wrap gap-1";

      if (wine.region) {
        const regionBtn = document.createElement("button");
        regionBtn.type = "button";
        regionBtn.className = "vb-chip vb-chip-btn";
        regionBtn.title = `Filter wines in ${wine.region}`;
        regionBtn.textContent = wine.region;
        regionBtn.addEventListener("click", () => {
          els.searchInput.value = "";
          els.varietySelect.value = "";
          els.minRatingInput.value = "";
          els.maxRatingInput.value = "";
          queryByRegionPath(wine.region, 0);
        });
        meta.appendChild(regionBtn);
      }

      if (wine.variety) {
        const varietyChip = document.createElement("span");
        varietyChip.className = "vb-chip";
        varietyChip.textContent = wine.variety;
        meta.appendChild(varietyChip);
      }

      if (wine.grape) {
        const grapeChip = document.createElement("span");
        grapeChip.className = "vb-chip";
        grapeChip.textContent = wine.grape;
        meta.appendChild(grapeChip);
      }

      card.append(top, meta);

      if (wine.notes) {
        const notes = document.createElement("p");
        notes.className = "vb-wine-notes";
        notes.textContent = wine.notes;
        card.appendChild(notes);
      }

      col.appendChild(card);
      els.wineGrid.appendChild(col);
    }

    const currentPage = Math.floor(state.offset / state.limit) + 1;
    const totalPages = Math.max(1, Math.ceil(state.total / state.limit));
    els.pageInfo.textContent = `Page ${currentPage} of ${totalPages}`;
    els.prevPageBtn.disabled = state.offset <= 0;
    els.nextPageBtn.disabled = state.offset + items.length >= state.total;
    els.pagination.classList.remove("d-none");

    els.rawJsonOutput.textContent = JSON.stringify(data, null, 2);
    applyViewMode();
  }

  function showRateLimitAlert(baseMessage, retrySeconds) {
    clearRetryCountdown();
    let remaining = Number.isFinite(retrySeconds) && retrySeconds > 0 ? retrySeconds : 60;
    showAlert(els.explorerAlert, "warning", `${baseMessage} You can retry in ${remaining}s.`);

    state.retryTimerId = window.setInterval(() => {
      remaining -= 1;
      if (remaining <= 0) {
        clearRetryCountdown();
        showAlert(els.explorerAlert, "success", "Rate limit window reset — you can query again.");
      } else {
        showAlert(els.explorerAlert, "warning", `${baseMessage} You can retry in ${remaining}s.`);
      }
    }, 1000);
  }

  async function executeWineQuery(path, shouldScroll = false) {
    hideAlert(els.explorerAlert);
    clearRetryCountdown();

    if (!state.apiKey) {
      els.emptyState.classList.remove("d-none");
      els.wineGrid.classList.add("d-none");
      els.rawJsonWrap.classList.add("d-none");
      els.pagination.classList.add("d-none");
      els.requestBar.classList.add("d-none");
      showAlert(els.explorerAlert, "warning", "Generate or enter an API key (wk_...) to query the live catalog.");
      return;
    }

    renderLoadingSkeletons();
    els.queryBtn.disabled = true;

    try {
      const { data, status, elapsedMs } = await apiFetch(path, { useAuth: true });
      updateRequestInspector("GET", path, status, elapsedMs);
      renderWines(data);
      if (shouldScroll) {
        els.requestBar.scrollIntoView({ behavior: "smooth", block: "nearest" });
      }
    } catch (err) {
      state.lastData = null;
      els.wineGrid.textContent = "";
      els.wineGrid.classList.add("d-none");
      els.rawJsonWrap.classList.add("d-none");
      els.pagination.classList.add("d-none");
      els.resultsSummary.textContent = "";
      updateRequestInspector("GET", path, err.status || 0, err.elapsedMs);

      if (err.status === 429) {
        showRateLimitAlert(err.message || "Rate limit exceeded.", err.retryAfter);
      } else {
        showAlert(els.explorerAlert, "danger", err.message || "Request failed.");
      }
    } finally {
      els.queryBtn.disabled = false;
    }
  }

  function queryByRegionPath(region, offset = 0) {
    const limit = Number(els.limitSelect.value) || 12;
    els.searchModeNote.classList.add("d-none");

    // Sync dropdown if this region exists
    const matchingOption = Array.from(els.regionSelect.options).find(
      (opt) => opt.value.toLowerCase() === region.toLowerCase()
    );
    if (matchingOption) {
      els.regionSelect.value = matchingOption.value;
    }

    const params = new URLSearchParams({
      limit: String(limit),
      offset: String(offset)
    });
    const path = `/wines/region/${encodeURIComponent(region)}?${params.toString()}`;
    return executeWineQuery(path, true);
  }

  function fetchWines(offset = 0, shouldScroll = false) {
    const limit = Number(els.limitSelect.value) || 12;
    const q = els.searchInput.value.trim();
    const params = new URLSearchParams();
    params.set("limit", String(limit));
    params.set("offset", String(offset));

    let path;
    if (q) {
      params.set("q", q);
      path = `/wines/search?${params.toString()}`;
      els.searchModeNote.classList.remove("d-none");
    } else {
      els.searchModeNote.classList.add("d-none");
      if (els.regionSelect.value) params.set("region", els.regionSelect.value);
      if (els.varietySelect.value) params.set("variety", els.varietySelect.value);
      if (els.minRatingInput.value !== "") params.set("min_rating", els.minRatingInput.value);
      if (els.maxRatingInput.value !== "") params.set("max_rating", els.maxRatingInput.value);
      path = `/wines?${params.toString()}`;
    }

    return executeWineQuery(path, shouldScroll);
  }

  // Event bindings
  document.querySelectorAll("[data-select-tier]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const tier = btn.getAttribute("data-select-tier");
      if (tier && els.signupTier) {
        els.signupTier.value = tier;
      }
    });
  });

  els.saveServerBtn?.addEventListener("click", async () => {
    hideAlert(els.serverMessage);
    const normalized = normalizeBaseUrl(els.serverUrlInput.value);
    if (!normalized) {
      showAlert(els.serverMessage, "danger", "Enter a valid http:// or https:// API base URL.");
      return;
    }

    state.baseUrl = normalized;
    state.referenceLoadedFor = "";
    writeStorage(URL_STORAGE, normalized);
    updateBaseUrlUI();

    const ok = await checkHealth();
    showAlert(
      els.serverMessage,
      ok ? "success" : "warning",
      ok ? `Connected to ${normalized}.` : `Saved ${normalized}, but /health did not respond yet.`
    );

    if (ok && state.apiKey) {
      await loadReferenceData();
      await fetchWines(0);
    }
  });

  els.resetServerBtn?.addEventListener("click", async () => {
    hideAlert(els.serverMessage);
    state.baseUrl = DEFAULT_BASE_URL;
    state.referenceLoadedFor = "";
    writeStorage(URL_STORAGE, "");
    updateBaseUrlUI();
    await checkHealth();
    showAlert(els.serverMessage, "info", `Reset to default API URL: ${DEFAULT_BASE_URL}`);
  });

  els.copySnippetBtn?.addEventListener("click", () => {
    const activePre = document.querySelector("#quickstart .tab-pane.active pre");
    if (!activePre) return;
    copyText(activePre.textContent || "", els.copySnippetBtn, "Copy");
  });

  els.signupForm?.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideAlert(els.signupAlert);
    els.keyRevealBox.classList.add("d-none");
    els.signupSubmit.disabled = true;

    try {
      const { data } = await apiFetch("/signup", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          email: els.signupEmail.value.trim(),
          tier: els.signupTier.value
        })
      });

      setApiKey(data.api_key);
      els.keyRevealValue.textContent = data.api_key;
      els.keyRevealBox.classList.remove("d-none");
      showAlert(
        els.signupAlert,
        "success",
        `API key created for ${data.email} (${data.tier} tier, ${data.rate_limit_per_minute} req/min). Loaded into the Explorer below.`
      );
      await loadReferenceData();
      await fetchWines(0);
    } catch (err) {
      showAlert(els.signupAlert, "danger", err.message || "Signup failed.");
    } finally {
      els.signupSubmit.disabled = false;
    }
  });

  els.copyRevealKeyBtn?.addEventListener("click", () => {
    copyText(els.keyRevealValue.textContent || "", els.copyRevealKeyBtn, "Copy key");
  });

  els.toggleKeyVisibilityBtn?.addEventListener("click", () => {
    const isPassword = els.apiKeyInput.type === "password";
    els.apiKeyInput.type = isPassword ? "text" : "password";
    els.toggleKeyVisibilityBtn.setAttribute("aria-label", isPassword ? "Hide API key" : "Show API key");
    els.toggleKeyVisibilityBtn.textContent = isPassword ? "Hide" : "Show";
  });

  els.useKeyBtn?.addEventListener("click", async () => {
    setApiKey(els.apiKeyInput.value);
    if (!state.apiKey) {
      showAlert(els.explorerAlert, "warning", "Please enter a valid wk_... API key.");
      return;
    }
    showAlert(els.explorerAlert, "success", "API key saved in this browser. Loading catalog…");
    await loadReferenceData();
    await fetchWines(0);
  });

  els.clearKeyBtn?.addEventListener("click", () => {
    clearRetryCountdown();
    setApiKey("");
    state.lastData = null;
    els.wineGrid.textContent = "";
    els.wineGrid.classList.add("d-none");
    els.rawJsonWrap.classList.add("d-none");
    els.pagination.classList.add("d-none");
    els.requestBar.classList.add("d-none");
    els.emptyState.classList.remove("d-none");
    els.resultsSummary.textContent = "";
    els.searchModeNote.classList.add("d-none");
    hideAlert(els.explorerAlert);
  });

  els.filterForm?.addEventListener("submit", (event) => {
    event.preventDefault();
    fetchWines(0);
  });

  els.searchInput?.addEventListener("input", () => {
    els.searchModeNote.classList.toggle("d-none", !els.searchInput.value.trim());
  });

  els.resetFiltersBtn?.addEventListener("click", () => {
    els.searchInput.value = "";
    els.regionSelect.value = "";
    els.varietySelect.value = "";
    els.minRatingInput.value = "";
    els.maxRatingInput.value = "";
    els.limitSelect.value = "12";
    els.searchModeNote.classList.add("d-none");
    if (state.apiKey) {
      fetchWines(0);
    }
  });

  els.viewCardsBtn?.addEventListener("click", () => {
    state.viewMode = "cards";
    applyViewMode();
  });

  els.viewJsonBtn?.addEventListener("click", () => {
    state.viewMode = "json";
    applyViewMode();
  });

  els.prevPageBtn?.addEventListener("click", () => {
    fetchWines(Math.max(0, state.offset - state.limit), true);
  });

  els.nextPageBtn?.addEventListener("click", () => {
    fetchWines(state.offset + state.limit, true);
  });

  // Boot
  updateBaseUrlUI();
  if (els.apiKeyInput) {
    els.apiKeyInput.value = state.apiKey;
  }

  checkHealth().then(async (online) => {
    if (online && state.apiKey) {
      await loadReferenceData();
      await fetchWines(0);
    }
  });
})();
