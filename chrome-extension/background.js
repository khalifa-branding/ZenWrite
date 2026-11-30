// ZenWrite AI Extension Background Service Worker (v2.0)
// Handles right-click context menus, inline compose-bar AI assistant (WhatsApp, Email, Chat),
// channel-aware formatting, and resilient multi-key / multi-model Gemini failover.

const DEFAULT_SETTINGS = {
  apiKey: "",
  aiModel: "auto",
  inlineWandEnabled: true,
  universalWandEnabled: true,
  disabledHosts: []
};

// Listen for extension installation to register context menus
function createMenuSafe(opts) {
  chrome.contextMenus.create(opts, () => {
    void chrome.runtime.lastError;
  });
}

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.removeAll(() => {
    void chrome.runtime.lastError;
    createMenuSafe({
      id: "zenwrite-parent",
      title: "ZenWrite AI Actions",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-counter-prompt",
      title: "🤖 Agent Counter-Prompt",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-perfect-prompt",
      title: "✨ 5-Part Master Prompt",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-grammar",
      title: "🪄 Correct Grammar",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-rephrase",
      title: "✍️ Rephrase Text",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-concise",
      title: "📄 Make Concise",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-expand",
      title: "📖 Elaborate / Expand",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-shorter",
      title: "✂️ Make Shorter",
      contexts: ["selection", "editable"]
    });

    // Change Tone parent
    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "tone-parent",
      title: "🎭 Change Tone",
      contexts: ["selection", "editable"]
    });

    const tones = [
      { id: "tone-professional", title: "👔 Professional" },
      { id: "tone-casual", title: "👕 Casual" },
      { id: "tone-persuasive", title: "🎯 Persuasive" },
      { id: "tone-friendly", title: "🤝 Friendly" },
      { id: "tone-urgent", title: "⚡ Urgent" },
      { id: "tone-sarcastic", title: "😏 Sarcastic" }
    ];
    tones.forEach(t => {
      createMenuSafe({
        parentId: "tone-parent",
        id: t.id,
        title: t.title,
        contexts: ["selection", "editable"]
      });
    });

    // Translate Parent
    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "translate-parent",
      title: "🌐 Translate To",
      contexts: ["selection", "editable"]
    });

    const languages = [
      { id: "translate-es", title: "🇪🇸 Spanish" },
      { id: "translate-fr", title: "🇫🇷 French" },
      { id: "translate-de", title: "🇩🇪 German" },
      { id: "translate-ja", title: "🇯🇵 Japanese" },
      { id: "translate-zh", title: "🇨🇳 Chinese" },
      { id: "translate-ar", title: "🇸🇦 Arabic" }
    ];
    languages.forEach(l => {
      createMenuSafe({
        parentId: "translate-parent",
        id: l.id,
        title: l.title,
        contexts: ["selection", "editable"]
      });
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-explain",
      title: "💡 Explain This",
      contexts: ["selection", "editable"]
    });

    createMenuSafe({
      parentId: "zenwrite-parent",
      id: "zenwrite-custom",
      title: "🤖 Run Custom Prompt...",
      contexts: ["selection", "editable"]
    });
  });
});

// Click handler for context menus
chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  if (!tab || !tab.id) return;

  const action = info.menuItemId;
  const selectionText = info.selectionText || "";

  if (action === "zenwrite-custom") {
    chrome.tabs.sendMessage(tab.id, {
      type: "GET_CUSTOM_PROMPT",
      selectionText: selectionText
    }).catch(err => console.warn("GET_CUSTOM_PROMPT sendMessage failed:", err));
    return;
  }

  chrome.tabs.sendMessage(tab.id, {
    type: "TRIGGER_AI_ACTION",
    action: action,
    selectionText: selectionText
  }).catch(err => console.warn("TRIGGER_AI_ACTION sendMessage failed:", err));
});

// Channel-specific formatting instructions for WhatsApp, Email, and Chat apps
function getChannelFormattingRules(channel, appName) {
  if (channel === "whatsapp") {
    return [
      "Target platform: WhatsApp messaging.",
      "Formatting rules for WhatsApp:",
      "- Keep it natural, mobile-friendly, and directly ready to send.",
      "- Use WhatsApp formatting ONLY when emphasis or lists are genuinely helpful: *bold* (single asterisks), _italic_ (underscores), ~strikethrough~, or simple '- ' bullet lines.",
      "- STRICTLY FORBIDDEN: Never output Markdown headings (#, ##), double asterisks (**bold**), Markdown links ([text](url)), horizontal rules (---), or pipe tables.",
      "- Preserve the original language (e.g., English, Hinglish, Arabic, Spanish, etc.) unless the user explicitly asked to translate.",
      "- Return ONLY the final ready-to-send WhatsApp message. No preamble, no quotes, no commentary."
    ].join("\n");
  }

  if (channel === "email") {
    return [
      `Target platform: Email (${appName || "Email Client"}).`,
      "Formatting rules for Email:",
      "- Write clean, well-structured plain email prose with natural spacing between short paragraphs.",
      "- STRICTLY FORBIDDEN: Never output raw Markdown symbols like **bold**, ## headings, or backticks unless the user's draft specifically contains code.",
      "- When writing a reply or full draft, include a natural greeting and a concise courteous sign-off (omit placeholder brackets like [Your Name] unless essential).",
      "- When polishing/shortening/rephrasing a partial snippet, preserve the snippet's scope without artificially adding Subject lines or headers unless already present.",
      "- Preserve the user's original language unless translation was requested.",
      "- Return ONLY the ready-to-send email body text. No preamble, no surrounding quotes, no commentary."
    ].join("\n");
  }

  if (channel === "chat") {
    return [
      `Target platform: Messaging / Chat (${appName || "Chat App"}).`,
      "Formatting rules for Chat:",
      "- Keep the message natural, clear, and conversational for direct messaging.",
      "- Avoid heavy Markdown headings (#), unnecessary formatting syntax, or stiff boilerplate.",
      "- Preserve the user's original language unless translation was requested.",
      "- Return ONLY the ready-to-send message text. No preamble, no quotes, no commentary."
    ].join("\n");
  }

  return [
    "Formatting rules:",
    "- Preserve the original language and structure unless asked to change them.",
    "- Return ONLY the final text ready to insert. No introductory remarks, no quotes, no commentary."
  ].join("\n");
}

// Build complete prompt for Inline Compose Assistant actions
function buildInlinePrompt({ action, draftText, threadContext, channel, appName, customInstruction, targetLanguage }) {
  const formattingRules = getChannelFormattingRules(channel, appName);
  const safeDraft = (draftText || "").trim();
  const safeThread = (threadContext || "").trim();
  const safeSteer = (customInstruction || "").trim();

  if (action === "write-reply") {
    const parts = [
      `You are ZenWrite AI, an intelligent writing assistant integrated inside ${appName || "a messaging app"}.`
    ];

    if (safeThread) {
      parts.push(`Recent conversation / message context:\n"""\n${safeThread}\n"""`);
    }
    if (safeDraft) {
      parts.push(`The user already started typing this rough draft/notes:\n"""\n${safeDraft}\n"""`);
    }
    if (safeSteer) {
      parts.push(`User's specific direction for the reply: "${safeSteer}"`);
    }

    if (safeThread && safeDraft && safeSteer) {
      parts.push("Task: Write a direct, context-aware reply to the LATEST UNANSWERED INCOMING MESSAGE(S) (and any specific quoted message) above, incorporating the user's rough draft and specific direction. Address every concrete point or request raised; never output a generic greeting like 'How can I help you today?'.");
    } else if (safeThread && safeSteer) {
      parts.push("Task: Write a direct, context-aware reply to the LATEST UNANSWERED INCOMING MESSAGE(S) (and any specific quoted message) above following the user's specific direction. Address every concrete point or request raised; never output a generic greeting.");
    } else if (safeThread && safeDraft) {
      parts.push("Task: Turn the user's rough draft into a clear, natural, ready-to-send reply directly answering the LATEST UNANSWERED INCOMING MESSAGE(S) above.");
    } else if (safeThread) {
      parts.push("Task: Write a natural, practical, context-aware reply that directly addresses EVERY specific request, question, or detail in the LATEST UNANSWERED INCOMING MESSAGE(S) (including any quoted context) above. Acknowledge their exact points clearly (e.g., files, links, folders, timings, actions) without inventing fake URLs or unavailable facts. NEVER reply with generic filler like 'Thanks for reaching out! How can I help you today?' when the message contains an actual request or topic.");
    } else if (safeSteer) {
      parts.push(`Task: Draft a ready-to-send message based on this request: "${safeSteer}".`);
    } else if (safeDraft) {
      parts.push("Task: Expand and polish the user's draft into a clear, ready-to-send reply.");
    } else {
      parts.push("Task: Write a short, polite, versatile check-in reply ready to customize.");
    }

    parts.push(formattingRules);
    return parts.join("\n\n");
  }

  let taskLine = "";
  switch (action) {
    case "improve":
      taskLine = "Task: Improve the user's message so it reads clearly, naturally, and effectively while preserving its exact intent, key details, and personal voice.";
      break;
    case "grammar":
      taskLine = "Task: Fix all spelling, grammar, punctuation, and awkward phrasing errors in the user's message. Keep the exact meaning, tone, and structure intact without rewriting unnecessarily.";
      break;
    case "rephrase":
      taskLine = "Task: Rephrase the user's message with fresh, smooth, well-crafted wording while keeping the exact same meaning and key details.";
      break;
    case "shorter":
      taskLine = "Task: Make the user's message noticeably shorter, tighter, and more direct while keeping the essential meaning intact.";
      break;
    case "longer":
      taskLine = "Task: Make the user's message slightly longer by adding helpful clarity, warmth, and natural context without becoming wordy or repetitive.";
      break;
    case "friendlier":
      taskLine = "Task: Rewrite the user's message to sound warmer, friendlier, and more approachable while keeping the original intent intact.";
      break;
    case "formal":
      taskLine = "Task: Rewrite the user's message to sound more formal, polite, and professional while keeping the original meaning intact.";
      break;
    case "translate":
      taskLine = `Task: Translate the user's message naturally into ${targetLanguage || "English"}, preserving tone, intent, and appropriate formatting.`;
      break;
    case "custom":
      if (safeDraft) {
        taskLine = `Task: Modify the user's message following this exact instruction: "${safeSteer}".`;
      } else {
        taskLine = `Task: Draft a ready-to-send message following this exact instruction: "${safeSteer}".`;
      }
      break;
    default:
      taskLine = "Task: Polish and improve the user's message while preserving its intent.";
  }

  const parts = [
    `You are ZenWrite AI, an inline writing assistant inside ${appName || "a messaging app"}.`,
    taskLine
  ];

  if (safeThread && (action === "improve" || action === "longer" || action === "friendlier" || action === "formal" || action === "custom")) {
    parts.push(`Surrounding conversation context (for tone & reference only — do NOT quote or repeat it unless needed):\n"""\n${safeThread.slice(-1200)}\n"""`);
  }

  if (safeDraft) {
    parts.push(`User's message:\n"""\n${safeDraft}\n"""`);
  }

  parts.push(formattingRules);
  return parts.join("\n\n");
}

// Listener for messages from content scripts and popup
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
  // New v2.0 Inline Magic Wand AI request (async response directly back to popover)
  if (request.type === "RUN_INLINE_AI") {
    const prompt = buildInlinePrompt({
      action: request.action,
      draftText: request.draftText || "",
      threadContext: request.threadContext || "",
      channel: request.channel || "general",
      appName: request.appName || "",
      customInstruction: request.customInstruction || "",
      targetLanguage: request.targetLanguage || ""
    });

    runGeminiRawPrompt(prompt, {
      temperature: request.action === "grammar" ? 0.15 : (request.regenerate ? 0.55 : 0.35),
      maxOutputTokens: 1024
    }).then(result => {
      sendResponse(result);
    }).catch(err => {
      sendResponse({ ok: false, error: err?.message || "Unexpected AI error" });
    });
    return true;
  }

  if (request.type === "GET_INLINE_SETTINGS") {
    chrome.storage.local.get(Object.keys(DEFAULT_SETTINGS)).then(stored => {
      const merged = { ...DEFAULT_SETTINGS, ...stored };
      sendResponse({
        hasApiKey: parseApiKeys(merged.apiKey).length > 0,
        aiModel: merged.aiModel || "auto",
        inlineWandEnabled: merged.inlineWandEnabled !== false,
        universalWandEnabled: merged.universalWandEnabled !== false,
        disabledHosts: Array.isArray(merged.disabledHosts) ? merged.disabledHosts : []
      });
    }).catch(() => {
      sendResponse({
        hasApiKey: false,
        aiModel: "auto",
        inlineWandEnabled: true,
        universalWandEnabled: true,
        disabledHosts: []
      });
    });
    return true;
  }

  if (request.type === "OPEN_EXTENSION_SETTINGS") {
    if (chrome.action && typeof chrome.action.openPopup === "function") {
      chrome.action.openPopup().then(() => sendResponse({ ok: true })).catch(() => {
        // openPopup may fail if called outside a user gesture in some browsers
        chrome.tabs.create({ url: chrome.runtime.getURL("popup.html") });
        sendResponse({ ok: true, openedTab: true });
      });
    } else {
      chrome.tabs.create({ url: chrome.runtime.getURL("popup.html") });
      sendResponse({ ok: true, openedTab: true });
    }
    return true;
  }

  // Legacy & Right-Click Context Menu Handlers (100% preserved)
  if (request.type === "RUN_CONTEXT_AWARE_AI") {
    const action = request.action;
    const selectionText = request.selectionText;
    const fullContext = request.fullContext;

    let promptInstruction = "";
    if (action === "zenwrite-counter-prompt") {
      promptInstruction = `You are an expert AI Agent Director and Prompt Engineer. The user is collaborating with an autonomous AI coding agent in a CLI/IDE terminal (such as Antigravity, Cursor, Claude Code, Aider, or Codex).

The user has highlighted the AI agent's latest response/output. Your task is to generate a context-aware, highly actionable NEXT-TURN COUNTER-PROMPT that the user can copy and paste directly back into the agent's terminal without reading, analyzing, or manually drafting a reply.

Goal: Acknowledge the plan/step proposed by the agent, confirm approval with no unnecessary delay, and give direct, imperative instructions to execute and implement the changes immediately.

Structure the generated counter-prompt cleanly as:
1. Short direct confirmation/evaluation of the current step.
2. Numbered list of concrete next actions/commands the agent must execute.
3. Explicit constraints (e.g. preserve working code, run integrity checks, keep comments).

Formatting rules:
- Return ONLY the exact counter-prompt text ready to paste into the terminal.
- Do not wrap the entire response in triple backticks.
- Do not include conversational introductory remarks like "Here is your counter prompt:".
- Make it authoritative, concise, and unambiguous.`;
    } else if (action === "zenwrite-perfect-prompt") {
      promptInstruction = `You are a world-class Prompt Engineer and AI Alignment Specialist. Your expertise lies in dissecting vague, rough, or unstructured user requests and transforming them into highly optimized, reliable, and context-aware master prompts.

Your objective is to take the rough draft or task description provided by the user and engineer it into a high-performing, production-ready master prompt following this exact 5-part structural blueprint:

# PERSONA & ROLE
[Define a highly specific, expert persona for the AI with deep domain authority]

# TASK OBJECTIVE
[State clearly and concisely what the AI must accomplish using active, imperative verbs]

# CONTEXT & BACKGROUND
[Provide the necessary situational awareness, problem space, and operational context]

# SPECIFIC RULES & CONSTRAINTS
- [Constraint 1: Required Methodology & Inclusion Criteria]
- [Constraint 2: Negative Constraints - What to Avoid]
- [Constraint 3: Edge Case & Quality Guidelines]
- [Constraint 4: Tone, Depth, and Technical Rigor]

# EXPECTED OUTPUT FORMAT
[Define the exact structure, layout, or markdown/JSON schema of the final response]

Meta-Engineering Rules:
- Use clear bracket placeholders like [Insert Text Here] or [Variable] for dynamic inputs.
- No Conversational Filler: Output ONLY the engineered master prompt. Do not wrap the whole response in triple backticks or include conversational introductory/concluding remarks.`;
    } else if (action === "zenwrite-grammar") {
      promptInstruction = "Proofread and correct the spelling, grammar, and sentence structure of the text. Keep all styling intact. Return ONLY the updated corrected text without any extra text or quotes.";
    } else if (action === "zenwrite-rephrase") {
      promptInstruction = "Rewrite and polish the target text to elevate its professional quality, clarity, and stylistic flow. Elevate vocabulary, eliminate passive voice, and remove wordiness while retaining all core semantic meanings, variables, and technical terms. Preserve all structural formatting, such as lists, headings, code blocks, and markdown syntax. Ensure the output reads elegantly and naturally. Return ONLY the polished, rewritten text. Do not wrap the output in quotes. Do not include any explanations.";
    } else if (action === "zenwrite-concise") {
      promptInstruction = "Make the text more concise and direct. Keep formatting. Return ONLY the direct concise text.";
    } else if (action === "zenwrite-shorter") {
      promptInstruction = "Rewrite the text to make it significantly shorter and more concise, keeping only the absolute core message. Return ONLY the shortened text without explanations.";
    } else if (action === "zenwrite-expand") {
      promptInstruction = "Expand and elaborate on the text by adding descriptive depth and context. Return ONLY the expanded text with markdown intact.";
    } else if (action === "zenwrite-explain") {
      promptInstruction = "Explain the following text or concept in a concise, informative manner. Focus on definitions, background context, and clear explanations. Keep it under 150 words.";
    } else if (action.startsWith("tone-")) {
      const tone = action.replace("tone-", "");
      promptInstruction = `Rewrite and adjust the tone of the target text to sound ${tone}. Preserve all markdown formatting, headings, and lists. Return ONLY the rewritten text without explanations, greetings, or extra quotes.`;
    } else if (action.startsWith("translate-")) {
      const langCode = action.replace("translate-", "");
      let language = "English";
      if (langCode === "es") language = "Spanish";
      else if (langCode === "fr") language = "French";
      else if (langCode === "de") language = "German";
      else if (langCode === "ja") language = "Japanese";
      else if (langCode === "zh") language = "Chinese";
      else if (langCode === "ar") language = "Arabic";

      promptInstruction = `Translate the target text into ${language}. Preserve all markdown formatting, links, and HTML structure. Return ONLY the translation without any conversational remarks.`;
    }

    if (promptInstruction && sender.tab && sender.tab.id) {
      runGeminiAI(promptInstruction, selectionText, fullContext).then(responseText => {
        if (action === "zenwrite-explain") {
          chrome.tabs.sendMessage(sender.tab.id, {
            type: "SHOW_EXPLANATION",
            text: selectionText,
            explanation: responseText || ""
          }).catch(err => console.warn("SHOW_EXPLANATION sendMessage failed:", err));
        } else {
          chrome.tabs.sendMessage(sender.tab.id, {
            type: "SHOW_DIFF",
            originalText: selectionText,
            proposedText: responseText || ""
          }).catch(err => console.warn("SHOW_DIFF sendMessage failed:", err));
        }
      }).catch(err => console.error("runGeminiAI execution failed:", err));
    }
  }

  else if (request.type === "RUN_CUSTOM_PROMPT_API") {
    const instruction = request.instruction;
    const selectionText = request.selectionText;
    const fullContext = request.fullContext;

    const promptInstruction = `Modify the text based on this specific instruction: "${instruction}". Return ONLY the modified text with markdown intact. Do not add conversational explanations.`;

    if (sender.tab && sender.tab.id) {
      runGeminiAI(promptInstruction, selectionText, fullContext).then(responseText => {
        chrome.tabs.sendMessage(sender.tab.id, {
          type: "SHOW_DIFF",
          originalText: selectionText,
          proposedText: responseText || ""
        }).catch(err => console.warn("SHOW_DIFF custom sendMessage failed:", err));
      }).catch(err => console.error("runGeminiAI custom execution failed:", err));
    }
  }

  else if (request.type === "FETCH_SETTINGS_FOR_PAGE") {
    chrome.storage.local.get(["apiKey", "aiModel"]).then(settings => {
      sendResponse(settings);
    });
    return true;
  }
});

// Parse single or comma/newline-separated Gemini API keys for resilient key-ring failover
function parseApiKeys(raw) {
  if (!raw || typeof raw !== "string") return [];
  return [...new Set(
    raw
      .split(/[\s,;]+/)
      .map(k => k.replace(/^["']|["']$/g, "").trim())
      .filter(k => k.length > 10)
  )];
}

function getModelLadder(selectedModel) {
  const defaultLadder = [
    "gemini-3.5-flash-lite",
    "gemini-3.8-flash",
    "gemini-3.6-flash",
    "gemini-3.5-flash",
    "gemini-2.5-flash",
    "gemini-2.5-flash-lite"
  ];
  const m = (selectedModel || "auto").trim();
  if (!m || m === "auto" || m === "gemini-3.6-flash" || m === "gemini-1.5-flash" || m === "gemini-pro") {
    return defaultLadder;
  }
  return [...new Set([m, ...defaultLadder])];
}

function parseRetrySeconds(msg) {
  const match = (msg || "").match(/retry in ([\d\.]+)\s*s/i);
  if (match && match[1]) {
    const secs = parseFloat(match[1]);
    if (!isNaN(secs) && secs > 0 && secs <= 20) return Math.ceil(secs);
  }
  return null;
}

// Core resilient Gemini caller returning structured { ok, text, model, error, code }
async function runGeminiRawPrompt(prompt, options = {}) {
  const settings = await chrome.storage.local.get(["apiKey", "aiModel"]);
  const keys = parseApiKeys(settings.apiKey || "");

  if (keys.length === 0) {
    return {
      ok: false,
      code: "API_KEY_MISSING",
      error: "Please add your Gemini API Key in ZenWrite Extension Settings to use AI actions."
    };
  }

  const modelsToTry = getModelLadder(settings.aiModel);
  const temperature = typeof options.temperature === "number" ? options.temperature : 0.25;
  const maxOutputTokens = options.maxOutputTokens || 2048;

  let lastError = null;

  for (const apiKey of keys) {
    let invalidKeyForAllModels = false;

    for (const model of modelsToTry) {
      if (invalidKeyForAllModels) break;
      const apiVersions = ["v1beta", "v1"];

      for (const apiVer of apiVersions) {
        const endpoint = `https://generativelanguage.googleapis.com/${apiVer}/models/${model}:generateContent?key=${encodeURIComponent(apiKey)}`;
        const MAX_RETRIES = 2;

        for (let attempt = 0; attempt < MAX_RETRIES; attempt++) {
          try {
            const response = await fetch(endpoint, {
              method: "POST",
              headers: {
                "Content-Type": "application/json",
                "x-goog-api-key": apiKey
              },
              body: JSON.stringify({
                contents: [{
                  parts: [{ text: prompt }]
                }],
                generationConfig: {
                  temperature,
                  maxOutputTokens
                }
              })
            });

            if (!response.ok) {
              const err = await response.json().catch(() => ({}));
              const errMsg = err.error?.message || `HTTP ${response.status}: ${response.statusText}`;
              const lower = errMsg.toLowerCase();

              if (response.status === 400 && (lower.includes("api key") || lower.includes("api_key_invalid"))) {
                lastError = new Error(errMsg);
                invalidKeyForAllModels = true;
                break;
              }

              if (response.status === 401 || response.status === 403) {
                lastError = new Error(errMsg);
                invalidKeyForAllModels = true;
                break;
              }

              if (response.status === 404 || lower.includes("not found") || lower.includes("not supported")) {
                break; // try next apiVer / model
              }

              const isRateLimit = response.status === 429 ||
                lower.includes("quota exceeded") ||
                lower.includes("rate") ||
                lower.includes("limit");

              const isServerOverload = response.status === 503 ||
                lower.includes("high demand") ||
                lower.includes("temporary") ||
                lower.includes("overloaded");

              if ((isRateLimit || isServerOverload) && attempt < MAX_RETRIES - 1 && keys.length === 1) {
                const parsedWait = parseRetrySeconds(errMsg);
                const waitSecs = parsedWait ? Math.min(parsedWait, 6) : 2;
                await new Promise(res => setTimeout(res, waitSecs * 1000));
                continue;
              }

              lastError = new Error(errMsg);
              if (isRateLimit || isServerOverload) {
                break; // fail over to next model / key
              }
              break;
            }

            const data = await response.json();
            const responseText = data.candidates?.[0]?.content?.parts
              ?.map(p => p.text || "")
              .join("")
              .trim();

            if (!responseText) {
              throw new Error("Empty response from AI model.");
            }

            return { ok: true, text: responseText, model };
          } catch (err) {
            lastError = err;
            break;
          }
        }
      }
    }
  }

  return {
    ok: false,
    code: "GENERATION_FAILED",
    error: lastError ? lastError.message : "Could not reach Gemini API. Check your internet connection and API key."
  };
}

// Context-menu Gemini wrapper (preserves legacy string return contract)
async function runGeminiAI(promptInstruction, textContent, fullContext = "") {
  let prompt = "";
  if (fullContext && fullContext.trim() && textContent && textContent.trim()) {
    prompt = `You are a professional writing assistant. You are helping the user edit a document.
Here is the FULL surrounding document context for style, tone, and reference:
"""
${fullContext}
"""

Here is the SPECIFIC section of text that the user wants you to modify:
"""
${textContent}
"""

Instruction: ${promptInstruction}

Requirements:
1. ONLY modify the SPECIFIC section of text requested. Do not change the surrounding document.
2. The revised section MUST blend in seamlessly with the surrounding document context. Match its exact tone, style, level of detail, vocabulary, and formatting.
3. Return ONLY the modified section of text. Do not wrap the output in quotes. Do not add any introductory, transition, or explanatory remarks (e.g., do not say "Here is the revised text:").`;
  } else {
    prompt = `You are a writing assistant. ${promptInstruction}\n\nTarget Text:\n"""\n${textContent}\n"""`;
  }

  const result = await runGeminiRawPrompt(prompt, { temperature: 0.2, maxOutputTokens: 2048 });
  if (result.ok) return result.text;
  return `AI Generation Error: ${result.error}`;
}
