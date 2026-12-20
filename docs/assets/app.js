(() => {
  const STORAGE_KEY = "vinobase_api_key";
  const baseUrl = (window.VINOBASE_CONFIG?.API_BASE_URL || "http://localhost:3000").replace(/\/+$/, "");

  const state = {
    apiKey: localStorage.getItem(STORAGE_KEY) || "",
    offset: 0,
    total: 0,
    limit: 20,
    lastQueryMode: "list"
  };

  const els = {
    apiBaseDisplay: document.getElementById("api-base-display"),
    healthBadge: document.getElementById("health-badge"),
    openapiLink: document.getElementById("openapi-link"),
    signupForm: document.getElementById("signup-form"),
    signupEmail: document.getElementById("signup-email"),
    signupTier: document.getElementById("signup-tier"),
    signupSubmit: document.getElementById("signup-submit"),
    signupMessage: document.getElementById("signup-message"),
    keyReveal: document.getElementById("key-reveal"),
    keyRevealValue: document.getElementById("key-reveal-value"),
    copyKeyBtn: document.getElementById("copy-key-btn"),
    apiKeyInput: document.getElementById("api-key-input"),
    saveKeyBtn: document.getElementById("save-key-btn"),
    clearKeyBtn: document.getElementById("clear-key-btn"),
    filterForm: document.getElementById("filter-form"),
    searchInput: document.getElementById("search-input"),
    regionSelect: document.getElementById("region-select"),
    varietySelect: document.getElementById("variety-select"),
    minRatingInput: document.getElementById("min-rating-input"),
    maxRatingInput: document.getElementById("max-rating-input"),
    limitSelect: document.getElementById("limit-select"),
    resetFiltersBtn: document.getElementById("reset-filters-btn"),
    explorerMessage: document.getElementById("explorer-message"),
    resultsSummary: document.getElementById("results-summary"),
    wineGrid: document.getElementById("wine-grid"),
    pagination: document.getElementById("pagination"),
    pageInfo: document.getElementById("page-info"),
    prevPageBtn: document.getElementById("prev-page-btn"),
    nextPageBtn: document.getElementById("next-page-btn"),
    curlSnippet: document.getElementById("curl-snippet")
  };

  function showAlert(container, kind, text) {
    container.textContent = text;
    container.className = `alert alert-${kind}`;
    container.classList.remove("hidden");
  }

  function hideElement(el) {
    el.classList.add("hidden");
  }

  function updateCurlSnippet() {
    const keyExample = state.apiKey ? state.apiKey : "wk_your_api_key";
    els.curlSnippet.textContent =
      `curl -H "x-api-key: ${keyExample}" "${baseUrl}/wines?region=Napa%20Valley%2C%20California&min_rating=92&limit=5"`;
  }

  function setApiKey(newKey) {
    state.apiKey = newKey.trim();
    els.apiKeyInput.value = state.apiKey;
    if (state.apiKey) {
      localStorage.setItem(STORAGE_KEY, state.apiKey);
    } else {
      localStorage.removeItem(STORAGE_KEY);
    }
    updateCurlSnippet();
  }

  async function apiFetch(path, options = {}) {
    const headers = new Headers(options.headers || {});
    if (options.useAuth && state.apiKey) {
      headers.set("x-api-key", state.apiKey);
    }

    const response = await fetch(`${baseUrl}${path}`, { ...options, headers });
    let data = null;
    const contentType = response.headers.get("content-type") || "";
    if (contentType.includes("application/json")) {
      data = await response.json();
    }

    if (!response.ok) {
      const retryAfter = response.headers.get("Retry-After");
      const message =
        response.status === 429 && retryAfter
          ? `${data?.message || "Rate limit exceeded."} Retry in ${retryAfter}s.`
          : data?.message || `Request failed with status ${response.status}.`;
      const error = new Error(message);
      error.status = response.status;
      throw error;
    }

    return data;
  }

  async function checkHealth() {
    try {
      const data = await apiFetch("/health");
      if (data?.status === "ok") {
        els.healthBadge.textContent = "API Online";
        els.healthBadge.className = "status-pill is-ok";
        return;
      }
      throw new Error("Unexpected health status");
    } catch {
      els.healthBadge.textContent = "API Offline";
      els.healthBadge.className = "status-pill is-error";
    }
  }

  async function loadReferenceData() {
    if (!state.apiKey) {
      return;
    }

    try {
      const [regionsData, varietiesData] = await Promise.all([
        apiFetch("/regions", { useAuth: true }),
        apiFetch("/varieties", { useAuth: true })
      ]);

      populateSelect(els.regionSelect, "All regions", regionsData.items || []);
      populateSelect(els.varietySelect, "All varieties", varietiesData.items || []);
    } catch {
      // Leave dropdowns usable if reference loading fails; main query surfaces the error.
    }
  }

  function populateSelect(selectEl, placeholder, items) {
    const previous = selectEl.value;
    selectEl.textContent = "";

    const defaultOpt = document.createElement("option");
    defaultOpt.value = "";
    defaultOpt.textContent = placeholder;
    selectEl.appendChild(defaultOpt);

    for (const item of items) {
      const option = document.createElement("option");
      option.value = item;
      option.textContent = item;
      selectEl.appendChild(option);
    }

    if (items.includes(previous)) {
      selectEl.value = previous;
    }
  }

  function renderWines(data) {
    els.wineGrid.textContent = "";
    const items = data.items || [];
    state.total = data.total || 0;
    state.limit = data.limit || state.limit;
    state.offset = data.offset || 0;

    if (items.length === 0) {
      els.resultsSummary.textContent = "No wines matched your query.";
      hideElement(els.pagination);
      return;
    }

    const start = state.offset + 1;
    const end = state.offset + items.length;
    els.resultsSummary.textContent = `Showing ${start}–${end} of ${state.total.toLocaleString()} wines`;

    for (const wine of items) {
      const card = document.createElement("article");
      card.className = "wine-card";

      const top = document.createElement("div");
      top.className = "wine-top";

      const title = document.createElement("h3");
      title.className = "wine-title";
      title.textContent = wine.name;

      const badge = document.createElement("span");
      badge.className = "rating-badge";
      badge.textContent = `${wine.rating}`;

      top.append(title, badge);

      const meta = document.createElement("div");
      meta.className = "wine-meta";

      if (wine.region) {
        const regionChip = document.createElement("span");
        regionChip.className = "chip";
        regionChip.textContent = wine.region;
        meta.appendChild(regionChip);
      }

      if (wine.variety) {
        const varietyChip = document.createElement("span");
        varietyChip.className = "chip";
        varietyChip.textContent = wine.variety;
        meta.appendChild(varietyChip);
      }

      if (wine.grape) {
        const grapeChip = document.createElement("span");
        grapeChip.className = "chip";
        grapeChip.textContent = wine.grape;
        meta.appendChild(grapeChip);
      }

      card.append(top, meta);

      if (wine.notes) {
        const notes = document.createElement("p");
        notes.className = "wine-notes";
        notes.textContent = wine.notes;
        card.appendChild(notes);
      }

      els.wineGrid.appendChild(card);
    }

    const currentPage = Math.floor(state.offset / state.limit) + 1;
    const totalPages = Math.max(1, Math.ceil(state.total / state.limit));
    els.pageInfo.textContent = `Page ${currentPage} of ${totalPages}`;
    els.prevPageBtn.disabled = state.offset <= 0;
    els.nextPageBtn.disabled = state.offset + items.length >= state.total;
    els.pagination.classList.remove("hidden");
  }

  async function fetchWines(offset = 0) {
    hideElement(els.explorerMessage);

    if (!state.apiKey) {
      showAlert(els.explorerMessage, "warn", "Enter or generate an API key (wk_...) first.");
      return;
    }

    const limit = Number(els.limitSelect.value) || 20;
    const q = els.searchInput.value.trim();
    const params = new URLSearchParams();
    params.set("limit", String(limit));
    params.set("offset", String(offset));

    let endpoint;
    if (q) {
      endpoint = "/wines/search";
      params.set("q", q);
      state.lastQueryMode = "search";
    } else {
      endpoint = "/wines";
      if (els.regionSelect.value) params.set("region", els.regionSelect.value);
      if (els.varietySelect.value) params.set("variety", els.varietySelect.value);
      if (els.minRatingInput.value !== "") params.set("min_rating", els.minRatingInput.value);
      if (els.maxRatingInput.value !== "") params.set("max_rating", els.maxRatingInput.value);
      state.lastQueryMode = "list";
    }

    els.resultsSummary.textContent = "Loading wines…";
    try {
      const data = await apiFetch(`${endpoint}?${params.toString()}`, { useAuth: true });
      renderWines(data);
    } catch (err) {
      els.wineGrid.textContent = "";
      els.resultsSummary.textContent = "";
      hideElement(els.pagination);
      showAlert(els.explorerMessage, err.status === 429 ? "warn" : "error", err.message);
    }
  }

  els.signupForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideElement(els.signupMessage);
    hideElement(els.keyReveal);
    els.signupSubmit.disabled = true;

    try {
      const payload = {
        email: els.signupEmail.value.trim(),
        tier: els.signupTier.value
      };

      const data = await apiFetch("/signup", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(payload)
      });

      setApiKey(data.api_key);
      els.keyRevealValue.textContent = data.api_key;
      els.keyReveal.classList.remove("hidden");
      showAlert(
        els.signupMessage,
        "ok",
        `Account created (${data.tier} tier, ${data.rate_limit_per_minute} req/min).`
      );
      await loadReferenceData();
      await fetchWines(0);
    } catch (err) {
      showAlert(els.signupMessage, "error", err.message);
    } finally {
      els.signupSubmit.disabled = false;
    }
  });

  els.copyKeyBtn.addEventListener("click", async () => {
    const keyText = els.keyRevealValue.textContent;
    if (!keyText) return;
    try {
      await navigator.clipboard.writeText(keyText);
      els.copyKeyBtn.textContent = "Copied!";
      setTimeout(() => {
        els.copyKeyBtn.textContent = "Copy key";
      }, 1500);
    } catch {
      els.copyKeyBtn.textContent = "Select & copy";
    }
  });

  els.saveKeyBtn.addEventListener("click", async () => {
    setApiKey(els.apiKeyInput.value);
    if (!state.apiKey) {
      showAlert(els.explorerMessage, "warn", "Please enter a valid wk_ API key.");
      return;
    }
    showAlert(els.explorerMessage, "ok", "API key saved locally in this browser.");
    await loadReferenceData();
    await fetchWines(0);
  });

  els.clearKeyBtn.addEventListener("click", () => {
    setApiKey("");
    els.wineGrid.textContent = "";
    els.resultsSummary.textContent = "";
    hideElement(els.pagination);
    hideElement(els.explorerMessage);
  });

  els.filterForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    await fetchWines(0);
  });

  els.resetFiltersBtn.addEventListener("click", () => {
    els.searchInput.value = "";
    els.regionSelect.value = "";
    els.varietySelect.value = "";
    els.minRatingInput.value = "";
    els.maxRatingInput.value = "";
    els.limitSelect.value = "20";
    if (state.apiKey) {
      fetchWines(0);
    }
  });

  els.prevPageBtn.addEventListener("click", () => {
    const nextOffset = Math.max(0, state.offset - state.limit);
    fetchWines(nextOffset);
  });

  els.nextPageBtn.addEventListener("click", () => {
    fetchWines(state.offset + state.limit);
  });

  // Init
  els.apiBaseDisplay.textContent = baseUrl;
  els.openapiLink.href = `${baseUrl}/openapi.yaml`;
  els.apiKeyInput.value = state.apiKey;
  updateCurlSnippet();
  checkHealth();
  if (state.apiKey) {
    loadReferenceData().then(() => fetchWines(0));
  }
})();
