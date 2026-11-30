// ZenWrite AI Extension Popup Controller (v2.0)

let currentTabHost = "";

function countKeys(raw) {
  if (!raw) return 0;
  return [...new Set(
    raw.split(/[\s,;]+/)
      .map(k => k.replace(/^["']|["']$/g, "").trim())
      .filter(k => k.length > 10)
  )].length;
}

function updateKeyBadge() {
  const input = document.getElementById("apiKeyInput");
  const badge = document.getElementById("keyCountBadge");
  if (!input || !badge) return;
  const n = countKeys(input.value);
  if (n > 0) {
    badge.textContent = n === 1 ? "1 key" : `${n} keys (failover)`;
    badge.style.display = "inline-block";
  } else {
    badge.style.display = "none";
  }
}

function showStatus(text) {
  const status = document.getElementById("statusMessage");
  if (!status) return;
  status.style.display = "block";
  status.className = "status-message success";
  status.textContent = text;
}

document.addEventListener("DOMContentLoaded", async () => {
  const settings = await chrome.storage.local.get([
    "apiKey",
    "aiModel",
    "inlineWandEnabled",
    "universalWandEnabled",
    "disabledHosts"
  ]);

  const apiKeyInput = document.getElementById("apiKeyInput");
  const modelSelect = document.getElementById("modelSelect");
  const inlineWandToggle = document.getElementById("inlineWandToggle");
  const universalWandToggle = document.getElementById("universalWandToggle");
  const currentSiteToggle = document.getElementById("currentSiteToggle");
  const siteToggleRow = document.getElementById("siteToggleRow");
  const currentHostLabel = document.getElementById("currentHostLabel");
  const toggleKeyBtn = document.getElementById("toggleKeyBtn");

  apiKeyInput.value = settings.apiKey || "";
  updateKeyBadge();

  const savedModel = settings.aiModel || "auto";
  const validModels = Array.from(modelSelect.options).map(o => o.value);
  modelSelect.value = validModels.includes(savedModel) ? savedModel : "auto";

  inlineWandToggle.checked = settings.inlineWandEnabled !== false;
  universalWandToggle.checked = settings.universalWandEnabled !== false;

  const disabledHosts = Array.isArray(settings.disabledHosts) ? settings.disabledHosts : [];

  // Detect active tab host for per-site quick toggle
  try {
    const tabs = await chrome.tabs.query({ active: true, currentWindow: true });
    const urlStr = tabs?.[0]?.url || "";
    if (urlStr.startsWith("http://") || urlStr.startsWith("https://")) {
      currentTabHost = new URL(urlStr).hostname.toLowerCase();
      currentHostLabel.textContent = currentTabHost;
      currentSiteToggle.checked = !disabledHosts.includes(currentTabHost);
      siteToggleRow.style.display = "flex";
    }
  } catch (e) {}

  apiKeyInput.addEventListener("input", updateKeyBadge);

  toggleKeyBtn.addEventListener("click", () => {
    const isPassword = apiKeyInput.type === "password";
    apiKeyInput.type = isPassword ? "text" : "password";
    toggleKeyBtn.innerHTML = isPassword
      ? '<i class="ti ti-eye-off"></i>'
      : '<i class="ti ti-eye"></i>';
  });

  // Persist toggle switches live so tabs update immediately without needing Save
  inlineWandToggle.addEventListener("change", async () => {
    await chrome.storage.local.set({ inlineWandEnabled: inlineWandToggle.checked });
    showStatus(inlineWandToggle.checked ? "Inline Magic Wand enabled" : "Inline Magic Wand paused");
  });

  universalWandToggle.addEventListener("change", async () => {
    await chrome.storage.local.set({ universalWandEnabled: universalWandToggle.checked });
    showStatus(universalWandToggle.checked ? "Universal wand enabled" : "Universal wand disabled");
  });

  currentSiteToggle.addEventListener("change", async () => {
    if (!currentTabHost) return;
    const latest = await chrome.storage.local.get(["disabledHosts"]);
    const set = new Set(Array.isArray(latest.disabledHosts) ? latest.disabledHosts : []);
    if (currentSiteToggle.checked) {
      set.delete(currentTabHost);
    } else {
      set.add(currentTabHost);
    }
    await chrome.storage.local.set({ disabledHosts: Array.from(set) });
    showStatus(currentSiteToggle.checked ? `Enabled on ${currentTabHost}` : `Disabled on ${currentTabHost}`);
  });

  document.getElementById("saveBtn").onclick = async () => {
    const apiKey = apiKeyInput.value.trim();
    const aiModel = modelSelect.value;

    await chrome.storage.local.set({
      apiKey,
      aiModel,
      inlineWandEnabled: inlineWandToggle.checked,
      universalWandEnabled: universalWandToggle.checked
    });

    showStatus("Settings saved successfully!");
    setTimeout(() => {
      window.close();
    }, 1100);
  };
});
