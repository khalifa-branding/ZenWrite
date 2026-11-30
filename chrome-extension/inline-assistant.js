// ZenWrite AI Inline Compose Assistant (v2.0)
// Injects a native-looking magic-wand trigger into WhatsApp Web, Gmail, Outlook Web,
// Yahoo Mail, Telegram Web, LinkedIn Messaging, Slack, Teams, Discord, and a clean
// floating fallback for other email/messaging web apps.

(function initZenWriteInlineAssistant() {
  if (window.__ZENWRITE_INLINE_LOADED__) return;
  // Skip non-HTML documents (SVG, XML, PDF viewers)
  if (document.contentType && !document.contentType.toLowerCase().includes("html")) return;
  window.__ZENWRITE_INLINE_LOADED__ = true;

  function isRuntimeAlive() {
    try {
      return Boolean(typeof chrome !== "undefined" && chrome.runtime && chrome.runtime.id);
    } catch (e) {
      return false;
    }
  }

  function safeSendMessage(payload) {
    if (!isRuntimeAlive()) {
      return Promise.resolve({ __contextInvalidated: true });
    }
    try {
      const maybePromise = chrome.runtime.sendMessage(payload);
      if (maybePromise && typeof maybePromise.then === "function") {
        return maybePromise.catch((err) => {
          const msg = (err && err.message) ? err.message : String(err || "");
          if (/Extension context invalidated|Receiving end does not exist|message port closed/i.test(msg)) {
            return { __contextInvalidated: true, error: msg };
          }
          return { ok: false, error: msg || "Extension communication error." };
        });
      }
      return Promise.resolve(maybePromise);
    } catch (err) {
      const msg = (err && err.message) ? err.message : String(err || "");
      return Promise.resolve({ __contextInvalidated: true, error: msg });
    }
  }

  // Never inject the inline wand inside ZenWrite itself
  const isZenWriteApp = () => {
    const title = (document.title || "").toLowerCase();
    return Boolean(
      document.getElementById("editorTextarea") &&
      (title.includes("zenwrite") || document.querySelector('meta[name="application-name"][content*="ZenWrite"]'))
    );
  };

  // Exact magic wand + 3 four-point sparkles icon matching the native compose bar look
  const WAND_SVG = `<svg viewBox="0 0 24 24" width="20" height="20" fill="currentColor" aria-hidden="true">
    <path d="M14.85 6.32a1.25 1.25 0 0 1 1.77 0l1.06 1.06a1.25 1.25 0 0 1 0 1.77L6.77 20.06a1.25 1.25 0 0 1-1.77 0l-1.06-1.06a1.25 1.25 0 0 1 0-1.77L14.85 6.32Zm.18 2.28-1.41 1.41 1.06 1.06 1.41-1.41-1.06-1.06Z"/>
    <path d="M10.5 2.5 11.2 4.3 13 5 11.2 5.7 10.5 7.5 9.8 5.7 8 5 9.8 4.3 10.5 2.5Z"/>
    <path d="M19.5 1.5 20.05 2.95 21.5 3.5 20.05 4.05 19.5 5.5 18.95 4.05 17.5 3.5 18.95 2.95 19.5 1.5Z"/>
    <path d="M20.2 10.5 20.75 11.95 22.2 12.5 20.75 13.05 20.2 14.5 19.65 13.05 18.2 12.5 19.65 11.95 20.2 10.5Z"/>
  </svg>`;

  const CORE_MENU_ACTIONS = [
    { id: "write-reply", label: "Write a reply", requiresText: false },
    { id: "improve", label: "Improve my message", requiresText: true },
    { id: "grammar", label: "Fix spelling and grammar", requiresText: true },
    { id: "rephrase", label: "Rephrase", requiresText: true },
    { id: "shorter", label: "Make it shorter", requiresText: true },
    { id: "longer", label: "Make it longer", requiresText: true },
    { id: "friendlier", label: "Make it friendlier", requiresText: true },
    { id: "formal", label: "Make it more formal", requiresText: true }
  ];

  const TRANSLATE_LANGUAGES = [
    "English", "Spanish", "French", "German", "Arabic", "Hindi", "Japanese", "Chinese"
  ];

  let settings = {
    inlineWandEnabled: true,
    universalWandEnabled: true,
    disabledHosts: [],
    hasApiKey: true
  };

  const mountedEditors = new WeakMap(); // editorEl -> { button, wrapper, adapter }
  let activePopoverState = null; // { editor, button, adapter, mode, action, resultText, originalText, lastSteer }
  let universalFloatingState = { editor: null, visible: false };
  let undoToastTimer = null;
  let lastUndoRecord = null; // { editor, adapter, previousText }
  let scanScheduled = false;

  // =========================================================================
  // 1. UTILITY HELPERS (Theme Detection, Text Extraction, Safe Replacement)
  // =========================================================================

  function cleanInvisibleText(text) {
    if (!text) return "";
    return text
      .replace(/[\u200B-\u200D\uFEFF]/g, "")
      .replace(/\r\n/g, "\n")
      .replace(/\u00A0/g, " ");
  }

  function isElementVisible(el) {
    if (!el || el.nodeType !== 1 || !el.isConnected || typeof el.getBoundingClientRect !== "function") return false;
    const rect = el.getBoundingClientRect();
    if (rect.width < 12 || rect.height < 12) return false;
    const style = window.getComputedStyle(el);
    return style.visibility !== "hidden" && style.display !== "none" && style.opacity !== "0";
  }

  function parseRgb(colorStr) {
    if (!colorStr || colorStr === "transparent") return null;
    const match = colorStr.match(/rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)(?:\s*,\s*([\d.]+))?\s*\)/i);
    if (!match) return null;
    const alpha = match[4] !== undefined ? parseFloat(match[4]) : 1;
    if (alpha < 0.08) return null;
    return { r: +match[1], g: +match[2], b: +match[3], a: alpha };
  }

  function detectDarkTheme(anchorEl) {
    // Walk up from anchor element to find first opaque background color
    let node = (anchorEl && anchorEl.nodeType === 1) ? anchorEl : null;
    while (node && node.nodeType === 1 && node !== document.documentElement) {
      try {
        const bg = parseRgb(window.getComputedStyle(node).backgroundColor);
        if (bg) {
          const luminance = (0.299 * bg.r + 0.587 * bg.g + 0.114 * bg.b) / 255;
          return luminance < 0.45;
        }
      } catch (e) {}
      node = node.parentElement;
    }
    if (document.body && document.body.nodeType === 1) {
      try {
        const bodyBg = parseRgb(window.getComputedStyle(document.body).backgroundColor);
        if (bodyBg) {
          return ((0.299 * bodyBg.r + 0.587 * bodyBg.g + 0.114 * bodyBg.b) / 255) < 0.45;
        }
      } catch (e) {}
      if (document.body.classList && document.body.classList.contains("dark")) {
        return true;
      }
    }
    if (document.documentElement && document.documentElement.getAttribute("data-theme") === "dark") {
      return true;
    }
    return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
  }

  function findSignatureElement(editor) {
    if (!editor || editor.tagName === "TEXTAREA" || editor.tagName === "INPUT") return null;
    return editor.querySelector('.gmail_signature, [data-smartmail="gmail_signature"], #Signature, div[id*="Signature"], .moz-signature');
  }

  function getEditorText(editor) {
    if (!editor) return "";
    if (editor.tagName === "TEXTAREA" || editor.tagName === "INPUT") {
      return cleanInvisibleText(editor.value || "").trim();
    }

    // Exclude email signatures when reading Gmail / Outlook compose body
    const sig = findSignatureElement(editor);
    if (sig) {
      const clone = editor.cloneNode(true);
      clone.querySelectorAll('.gmail_signature, [data-smartmail="gmail_signature"], #Signature, div[id*="Signature"], .moz-signature, .gmail_quote, blockquote[type="cite"]').forEach(n => n.remove());
      return cleanInvisibleText(clone.innerText || clone.textContent || "").trim();
    }

    return cleanInvisibleText(editor.innerText || editor.textContent || "").trim();
  }

  function selectEditableBodyExcludingSignature(editor) {
    const sel = window.getSelection();
    if (!sel) return false;
    const range = document.createRange();
    const sig = findSignatureElement(editor);
    if (sig && editor.contains(sig)) {
      range.setStart(editor, 0);
      range.setEndBefore(sig);
    } else {
      range.selectNodeContents(editor);
    }
    sel.removeAllRanges();
    sel.addRange(range);
    return true;
  }

  function findTopLevelChildContaining(parent, descendant) {
    let curr = descendant;
    while (curr && curr.parentElement !== parent) {
      curr = curr.parentElement;
    }
    return curr;
  }

  function writeTextBeforeSignature(editor, sig, cleanOut) {
    const sigTop = findTopLevelChildContaining(editor, sig);
    if (!sigTop || sigTop.parentElement !== editor) return false;

    // Remove all existing body nodes strictly before the signature block
    while (editor.firstChild && editor.firstChild !== sigTop) {
      editor.removeChild(editor.firstChild);
    }

    const frag = document.createDocumentFragment();
    let lastInserted = null;

    if (cleanOut.length > 0) {
      const lines = cleanOut.split("\n");
      lines.forEach((line) => {
        const div = document.createElement("div");
        if (line === "") {
          div.appendChild(document.createElement("br"));
        } else {
          div.textContent = line;
        }
        frag.appendChild(div);
        lastInserted = div;
      });
      // Clean blank spacer line above signature
      const spacer = document.createElement("div");
      spacer.appendChild(document.createElement("br"));
      frag.appendChild(spacer);
    } else {
      const emptyLine = document.createElement("div");
      emptyLine.appendChild(document.createElement("br"));
      frag.appendChild(emptyLine);
      lastInserted = emptyLine;
    }

    editor.insertBefore(frag, sigTop);

    // Place caret cleanly at the end of the inserted body (above the signature)
    try {
      editor.focus();
      const sel = window.getSelection();
      if (sel && lastInserted) {
        const range = document.createRange();
        range.selectNodeContents(lastInserted);
        range.collapse(false);
        sel.removeAllRanges();
        sel.addRange(range);
      }
    } catch (e) {}

    editor.dispatchEvent(new InputEvent("input", { bubbles: true, inputType: "insertFromPaste", data: cleanOut }));
    return true;
  }

  // Multi-strategy text insertion that reliably updates Lexical (WhatsApp),
  // Slate (Discord), Quill (Slack), CKEditor (Teams), Gmail, Outlook, and <textarea>
  function writeTextToEditor(editor, newText) {
    if (!editor) return false;

    const cleanOut = (newText || "").replace(/\r\n/g, "\n");

    // 1. Standard <textarea> / <input>
    if (editor.tagName === "TEXTAREA" || editor.tagName === "INPUT") {
      editor.focus();
      const proto = editor.tagName === "TEXTAREA"
        ? window.HTMLTextAreaElement.prototype
        : window.HTMLInputElement.prototype;
      const nativeSetter = Object.getOwnPropertyDescriptor(proto, "value")?.set;
      if (nativeSetter) {
        nativeSetter.call(editor, cleanOut);
      } else {
        editor.value = cleanOut;
      }
      editor.dispatchEvent(new Event("input", { bubbles: true }));
      editor.dispatchEvent(new Event("change", { bubbles: true }));
      try {
        editor.setSelectionRange(cleanOut.length, cleanOut.length);
      } catch (e) {}
      return true;
    }

    // 2. ContentEditable with email signature (Gmail .gmail_signature / Outlook #Signature)
    // Bypass execCommand so Chromium never clones the signature container onto inserted lines
    const sig = findSignatureElement(editor);
    if (sig && editor.contains(sig)) {
      if (writeTextBeforeSignature(editor, sig, cleanOut)) {
        return true;
      }
    }

    // 3. ContentEditable editors (WhatsApp Lexical, Gmail without sig, Outlook, Telegram, LinkedIn, Slack, Teams, Discord)
    editor.focus();
    const prevTextBeforeWrite = getEditorText(editor);
    selectEditableBodyExcludingSignature(editor);

    const runExecOrDomFallback = () => {
      const normalizedExpected = cleanInvisibleText(cleanOut).trim();

      // Strategy B: Native execCommand('insertText') — works across Gmail, Outlook, LinkedIn, Telegram, preserves Ctrl+Z
      try {
        editor.focus();
        selectEditableBodyExcludingSignature(editor);
        document.execCommand("insertText", false, cleanOut);
        const afterExec = getEditorText(editor);
        if (afterExec === normalizedExpected || (normalizedExpected && afterExec.includes(normalizedExpected.slice(0, Math.min(24, normalizedExpected.length))))) {
          editor.dispatchEvent(new InputEvent("input", { bubbles: true, inputType: "insertFromPaste", data: cleanOut }));
          return true;
        }
      } catch (e) {}

      // Strategy C: Direct DOM replacement fallback
      try {
        editor.focus();
        const sel = window.getSelection();
        if (sel && sel.rangeCount > 0) {
          selectEditableBodyExcludingSignature(editor);
          const range = sel.getRangeAt(0);
          range.deleteContents();
          const frag = document.createDocumentFragment();
          const lines = cleanOut.split("\n");
          lines.forEach((line, idx) => {
            if (idx > 0) frag.appendChild(document.createElement("br"));
            frag.appendChild(document.createTextNode(line));
          });
          range.insertNode(frag);
          range.collapse(false);
          sel.removeAllRanges();
          sel.addRange(range);
        }
        editor.dispatchEvent(new Event("input", { bubbles: true }));
        return true;
      } catch (e) {
        console.warn("[ZenWrite Inline] Fallback write failed:", e);
        return false;
      }
    };

    // Strategy A: Synthetic ClipboardEvent('paste') — gold standard for Lexical (WhatsApp) & Slate (Discord)
    let pasteHandled = false;
    try {
      const dt = new DataTransfer();
      dt.setData("text/plain", cleanOut);
      const pasteEvent = new ClipboardEvent("paste", {
        clipboardData: dt,
        bubbles: true,
        cancelable: true
      });
      editor.dispatchEvent(pasteEvent);
      if (pasteEvent.defaultPrevented) {
        pasteHandled = true;
      }
    } catch (e) {}

    if (pasteHandled) {
      // Guard against frameworks that preventDefault synchronously and commit DOM async (Lexical/React 18)
      setTimeout(() => {
        if (editor.isConnected && getEditorText(editor) === prevTextBeforeWrite && prevTextBeforeWrite !== cleanInvisibleText(cleanOut).trim()) {
          runExecOrDomFallback();
        }
      }, 45);
      return true;
    }

    return runExecOrDomFallback();
  }

  // =========================================================================
  // 2. SITE ADAPTERS (WhatsApp Web, Gmail, Outlook, Yahoo, Telegram, LinkedIn, Slack, Teams, Discord)
  // =========================================================================

  function findCommonFlexRow(a, b, boundary) {
    let curr = b ? b.parentElement : null;
    while (curr && curr !== boundary && curr !== document.body) {
      if (a && curr.contains(a)) {
        const style = window.getComputedStyle(curr);
        if (style.display.includes("flex") && !style.flexDirection.startsWith("column")) {
          return curr;
        }
      }
      curr = curr.parentElement;
    }
    return null;
  }

  function findDirectChildContaining(parent, descendant) {
    let curr = descendant;
    while (curr && curr.parentElement !== parent) {
      curr = curr.parentElement;
    }
    return curr;
  }

  const SITE_ADAPTERS = [
    // 1. WhatsApp Web (matches both uploaded reference screenshots)
    {
      id: "whatsapp",
      appName: "WhatsApp",
      channel: "whatsapp",
      accent: "#00A884",
      matches: (host) => host === "web.whatsapp.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('footer div[contenteditable="true"][role="textbox"], footer div[contenteditable="true"][data-tab="10"]');
        return Array.from(candidates).filter(el => {
          if (!isElementVisible(el)) return false;
          if (el.closest("#side")) return false;
          const label = (el.getAttribute("aria-label") || el.getAttribute("aria-placeholder") || "").toLowerCase();
          if (label.includes("search")) return false;
          return true;
        });
      },
      mountButton: (editor, btn) => {
        const footer = editor.closest("footer");
        if (!footer) return null;

        // Look for the emoji/sticker/expressions button inside footer to sit right after it (before "Type a message")
        const emojiEl = footer.querySelector(
          'button[aria-label*="Emoji" i], button[aria-label*="Sticker" i], button[aria-label*="Expressions" i], span[data-icon="smiley"], span[data-icon="expressions"], span[data-icon="emoji"], span[data-icon="sticker"]'
        );

        let targetRow = emojiEl ? findCommonFlexRow(emojiEl, editor, footer) : null;
        if (!targetRow) {
          // Walk up from editor to find the horizontal flex pill row inside footer
          let p = editor.parentElement;
          while (p && p !== footer) {
            const st = window.getComputedStyle(p);
            if (st.display.includes("flex") && !st.flexDirection.startsWith("column") && p.children.length >= 2) {
              targetRow = p;
              break;
            }
            p = p.parentElement;
          }
        }

        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-whatsapp";
        wrapper.setAttribute("data-zw-slot", "whatsapp");
        wrapper.appendChild(btn);

        if (targetRow) {
          const editorBranch = findDirectChildContaining(targetRow, editor);
          if (editorBranch && editorBranch.parentElement === targetRow) {
            targetRow.insertBefore(wrapper, editorBranch);
            return wrapper;
          }
        }

        // Safe fallback directly before editor's immediate container
        if (editor.parentElement) {
          editor.parentElement.insertBefore(wrapper, editor);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const main = document.querySelector("#main");
        if (!main) return "";

        const timestampRx = /^\d{1,2}:\d{2}(?:\s?[ap]\.?m\.?)?$/i;
        const noiseRx = /^(today|yesterday|forwarded|edited|deleted|this message was deleted|messages and calls are end-to-end encrypted\.?.*)$/i;
        const mainRect = main.getBoundingClientRect();
        const mainMidX = mainRect.left + (mainRect.width / 2);

        const headerTitleEl = main.querySelector('header span[dir="auto"][title], header span[dir="auto"]');
        const chatTitle = headerTitleEl ? cleanInvisibleText(headerTitleEl.textContent || "").trim() : "";

        // Check if user explicitly clicked "Reply" on a specific message (quoted preview bar inside footer)
        let composerReplyTarget = "";
        const footer = main.querySelector("footer");
        if (footer) {
          const cancelReplyBtn = footer.querySelector(
            'button[aria-label*="Cancel reply" i], button[aria-label*="Close" i], span[data-icon="x"], span[data-icon="x-alt"]'
          );
          if (cancelReplyBtn) {
            const replyBar = cancelReplyBtn.closest('div[tabindex], div[role="button"]')?.parentElement || cancelReplyBtn.parentElement?.parentElement;
            if (replyBar && !replyBar.querySelector('div[contenteditable="true"]')) {
              const barText = cleanInvisibleText(replyBar.innerText || replyBar.textContent || "")
                .split("\n")
                .map(s => s.trim())
                .filter(s => s && !timestampRx.test(s))
                .join(" — ");
              if (barText) composerReplyTarget = barText.slice(0, 400);
            }
          }
        }

        // Helper: collect clean readable lines from a DOM subtree without timestamps/UI noise
        const extractCleanTextLines = (root, skipNodes = []) => {
          if (!root) return [];
          const out = [];
          const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
          let node;
          while ((node = walker.nextNode())) {
            const parentEl = node.parentElement;
            if (!parentEl) continue;
            if (skipNodes.some(sk => sk && sk.contains(parentEl))) continue;
            if (parentEl.closest('button[aria-label*="Context menu" i], button[aria-label*="React" i], [data-icon]')) continue;
            const raw = cleanInvisibleText(node.nodeValue || "").trim();
            if (!raw || timestampRx.test(raw) || noiseRx.test(raw)) continue;
            // Skip pure single-character UI bullets/counters
            if (/^[\d]+$/.test(raw) && raw.length <= 2 && parentEl.closest('[aria-label*="reaction" i]')) continue;
            out.push(raw);
          }
          // Deduplicate consecutive identical tokens
          const deduped = [];
          out.forEach(t => {
            if (deduped[deduped.length - 1] !== t) deduped.push(t);
          });
          return deduped;
        };

        // 4-Tier resilient message row discovery strictly inside #main (excluding header & footer)
        const isInMessageList = (el) => Boolean(el && main.contains(el) && !el.closest("header") && !el.closest("footer"));

        let rowEls = Array.from(main.querySelectorAll('[data-id^="true_"], [data-id^="false_"]')).filter(isInMessageList);
        if (rowEls.length === 0) {
          rowEls = Array.from(main.querySelectorAll(".message-in, .message-out")).filter(isInMessageList);
        }
        if (rowEls.length === 0) {
          rowEls = Array.from(main.querySelectorAll("[data-pre-plain-text]"))
            .filter(isInMessageList)
            .map(el => el.closest('[role="row"]') || el.parentElement || el);
        }
        if (rowEls.length === 0) {
          rowEls = Array.from(main.querySelectorAll('[role="row"]')).filter(isInMessageList);
        }

        // Remove nested duplicates (keep outermost message container per message)
        rowEls = rowEls.filter((el, idx, arr) => !arr.some((other, j) => j !== idx && other.contains(el)));

        const parsedMessages = [];
        rowEls.slice(-14).forEach((row) => {
          // Determine sender direction: You (outgoing) vs Them (incoming)
          const dataIdEl = row.matches("[data-id]") ? row : row.querySelector("[data-id]");
          const dataId = dataIdEl ? (dataIdEl.getAttribute("data-id") || "") : "";
          let isOutgoing = null;

          if (dataId.startsWith("true_")) isOutgoing = true;
          else if (dataId.startsWith("false_")) isOutgoing = false;
          else if (row.classList.contains("message-out") || row.querySelector(".message-out")) isOutgoing = true;
          else if (row.classList.contains("message-in") || row.querySelector(".message-in")) isOutgoing = false;
          else if (row.querySelector('[data-icon="msg-dblcheck"], [data-icon="msg-check"], [data-icon="msg-time"], [aria-label*="Read" i], [aria-label*="Delivered" i]')) {
            isOutgoing = true;
          } else {
            // Alignment heuristic inside #main chat canvas
            const bubble = row.querySelector('[data-pre-plain-text], .copyable-text') || row.firstElementChild || row;
            const bRect = bubble.getBoundingClientRect();
            if (bRect.width > 0 && mainRect.width > 0) {
              const bubbleCenter = bRect.left + (bRect.width / 2);
              isOutgoing = bubbleCenter > mainMidX + 20;
            } else {
              isOutgoing = false;
            }
          }

          // Separate quoted message (reply banner inside bubble) from main message body
          const prePlainEl = row.matches("[data-pre-plain-text]") ? row : row.querySelector("[data-pre-plain-text]");
          const quotedEl = row.querySelector('[aria-label*="Quoted message" i], [data-testid*="quoted" i], .quoted-mention') ||
            (prePlainEl ? Array.from(row.querySelectorAll('[role="button"]')).find(b => !prePlainEl.contains(b) && (b.innerText || "").trim().length > 2) : null);

          let quotedText = "";
          if (quotedEl) {
            const qLines = extractCleanTextLines(quotedEl);
            // If first line is just sender name and second line is quote body, join cleanly
            if (qLines.length > 0) {
              quotedText = qLines.join(": ").slice(0, 320);
            }
          }

          let bodyText = "";
          if (prePlainEl) {
            const selectableNodes = Array.from(prePlainEl.querySelectorAll('.selectable-text, [data-testid="selectable-text"]'));
            if (selectableNodes.length > 0) {
              const topSelectable = selectableNodes.filter((n, i, a) => !a.some((o, j) => j !== i && o.contains(n)));
              bodyText = topSelectable.map(n => cleanInvisibleText(n.innerText || n.textContent || "").trim()).filter(Boolean).join("\n");
            }
            if (!bodyText) {
              bodyText = extractCleanTextLines(prePlainEl, [quotedEl]).join(" ");
            }
          }
          if (!bodyText) {
            bodyText = extractCleanTextLines(row, [quotedEl]).join(" ");
          }

          bodyText = bodyText.trim();
          if (!bodyText && !quotedText) return;

          // Filter out standalone date divider rows that slipped through [role="row"] fallback
          if (!quotedText && noiseRx.test(bodyText)) return;

          // Optional sender name from data-pre-plain-text="[2:50 pm, 30/11/2026] MADHU TRESCON: "
          let senderName = "";
          if (prePlainEl) {
            const meta = prePlainEl.getAttribute("data-pre-plain-text") || "";
            const m = meta.match(/\]\s*([^:]+):\s*$/);
            if (m && m[1]) senderName = m[1].trim();
          }

          const combined = quotedText
            ? `(replying to "${quotedText}") ${bodyText}`
            : bodyText;

          parsedMessages.push({
            isOutgoing: Boolean(isOutgoing),
            sender: isOutgoing ? "You" : (senderName || chatTitle || "Them"),
            text: combined
          });
        });

        // Identify the trailing unanswered incoming burst (every incoming message after your last sent message)
        let lastOutgoingIdx = -1;
        for (let i = parsedMessages.length - 1; i >= 0; i--) {
          if (parsedMessages[i].isOutgoing) {
            lastOutgoingIdx = i;
            break;
          }
        }
        const unansweredIncoming = parsedMessages.slice(lastOutgoingIdx + 1).filter(m => !m.isOutgoing);

        const sections = [];
        if (chatTitle) sections.push(`Chat with: ${chatTitle}`);

        if (composerReplyTarget) {
          sections.push(`SPECIFIC MESSAGE THE USER IS REPLYING TO:\n${composerReplyTarget}`);
        }

        if (unansweredIncoming.length > 0) {
          const unansweredBlock = unansweredIncoming.map(m => `- ${m.sender}: ${m.text}`).join("\n");
          sections.push(`LATEST UNANSWERED INCOMING MESSAGE(S) TO REPLY TO:\n${unansweredBlock}`);
        }

        if (parsedMessages.length > 0) {
          const historyLines = parsedMessages.slice(-10).map(m => `${m.isOutgoing ? "You" : m.sender}: ${m.text}`).join("\n");
          sections.push(`Recent conversation history (oldest to newest):\n${historyLines}`);
        }

        return sections.join("\n\n").slice(-3000);
      }
    },

    // 2. Gmail
    {
      id: "gmail",
      appName: "Gmail",
      channel: "email",
      accent: "#1A73E8",
      matches: (host) => host === "mail.google.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('div[role="textbox"][g_editable="true"], div.Am.Al.editable[contenteditable="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const composeRoot = editor.closest('div.M9, div[role="dialog"], table.iN, div.AD, form') || editor.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-gmail";
        wrapper.setAttribute("data-zw-slot", "gmail");
        wrapper.appendChild(btn);

        if (composeRoot) {
          // Gmail bottom action toolbar (tr.btC) next to formatting/attach controls
          const toolbarRow = composeRoot.querySelector("tr.btC");
          if (toolbarRow) {
            const actionCell = toolbarRow.querySelector("td.gU.a0z, td.oc.gU, td.gU");
            if (actionCell) {
              const td = document.createElement("td");
              td.className = "zw-inline-wand-td";
              td.setAttribute("data-zw-slot", "gmail");
              td.appendChild(wrapper);
              actionCell.parentElement.insertBefore(td, actionCell.nextSibling);
              return td;
            }
          }
          // Alternate Gmail compact toolbar
          const sendBtn = composeRoot.querySelector('[role="button"][data-tooltip*="Send" i], [role="button"][aria-label*="Send" i]');
          if (sendBtn && sendBtn.parentElement && sendBtn.parentElement.parentElement) {
            sendBtn.parentElement.parentElement.appendChild(wrapper);
            return wrapper;
          }
        }

        if (editor.parentElement) {
          editor.parentElement.appendChild(wrapper);
          return wrapper;
        }
        return null;
      },
      getThreadContext: (editor) => {
        const parts = [];
        const subjectEl = document.querySelector("h2.hP");
        const composeRoot = editor ? editor.closest('div.M9, div[role="dialog"], form') : null;
        const subjectInput = composeRoot ? composeRoot.querySelector('input[name="subjectbox"]') : null;
        const subject = (subjectEl?.textContent || subjectInput?.value || "").trim();
        if (subject) parts.push(`Subject: ${subject}`);

        const bodies = Array.from(document.querySelectorAll(".a3s.aiL, .ii.gt")).filter(isElementVisible);
        const latest = bodies[bodies.length - 1];
        if (latest) {
          const clone = latest.cloneNode(true);
          clone.querySelectorAll(".gmail_quote, .gmail_attr, blockquote").forEach(n => n.remove());
          const bodyTxt = cleanInvisibleText(clone.innerText || clone.textContent || "").trim();
          if (bodyTxt) parts.push(`Latest incoming email:\n${bodyTxt}`);
        }
        return parts.join("\n\n").slice(0, 2800);
      }
    },

    // 3. Outlook Web (Live / Office 365)
    {
      id: "outlook",
      appName: "Outlook",
      channel: "email",
      accent: "#0F6CBD",
      matches: (host) => host === "outlook.live.com" || host === "outlook.office.com" || host === "outlook.office365.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('div[role="textbox"][contenteditable="true"][aria-label*="Message body" i], div[id^="editorParent"] div[contenteditable="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const composeArea = editor.closest('[data-app-section="MailCompose"], [role="region"], form') || editor.parentElement?.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-outlook";
        wrapper.setAttribute("data-zw-slot", "outlook");
        wrapper.appendChild(btn);

        if (composeArea) {
          const sendBtn = composeArea.querySelector('button[aria-label*="Send" i], button[title*="Send" i]');
          if (sendBtn && sendBtn.parentElement) {
            sendBtn.parentElement.insertBefore(wrapper, sendBtn.nextSibling);
            return wrapper;
          }
        }

        if (editor.parentElement) {
          editor.parentElement.insertBefore(wrapper, editor);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const parts = [];
        const subjectEl = document.querySelector('[role="main"] [role="heading"], input[aria-label*="Add a subject" i]');
        const subj = (subjectEl?.value || subjectEl?.textContent || "").trim();
        if (subj) parts.push(`Subject: ${subj}`);

        const readBody = document.querySelector('div[aria-label="Message body"][role="document"], div.ReadingPaneContent');
        if (readBody) {
          const txt = cleanInvisibleText(readBody.innerText || readBody.textContent || "").trim();
          if (txt) parts.push(`Latest incoming email:\n${txt}`);
        }
        return parts.join("\n\n").slice(0, 2800);
      }
    },

    // 4. Yahoo Mail
    {
      id: "yahoo",
      appName: "Yahoo Mail",
      channel: "email",
      accent: "#6001D2",
      matches: (host) => host === "mail.yahoo.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('[data-test-id="rte"][contenteditable="true"], div[role="textbox"][aria-label*="Message body" i]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-email";
        wrapper.setAttribute("data-zw-slot", "yahoo");
        wrapper.appendChild(btn);

        const toolbar = document.querySelector('[data-test-id="compose-toolbar"], [data-test-id="compose-send-button"]')?.parentElement;
        if (toolbar) {
          toolbar.appendChild(wrapper);
          return wrapper;
        }
        if (editor.parentElement) {
          editor.parentElement.appendChild(wrapper);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const body = document.querySelector('[data-test-id="message-view-body-content"]');
        if (!body) return "";
        return cleanInvisibleText(body.innerText || body.textContent || "").trim().slice(0, 2600);
      }
    },

    // 5. Telegram Web (Web K & Web A)
    {
      id: "telegram",
      appName: "Telegram",
      channel: "chat",
      accent: "#3390EC",
      matches: (host) => host === "web.telegram.org",
      findEditors: () => {
        const candidates = document.querySelectorAll('.input-message-input[contenteditable="true"], #editable-message-text[contenteditable="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-telegram";
        wrapper.setAttribute("data-zw-slot", "telegram");
        wrapper.appendChild(btn);

        const inputContainer = editor.closest(".new-message-wrapper, .input-message-container, .message-input-wrapper") || editor.parentElement;
        if (inputContainer && inputContainer.contains(editor)) {
          const branch = findDirectChildContaining(inputContainer, editor);
          if (branch && branch.parentElement === inputContainer) {
            inputContainer.insertBefore(wrapper, branch);
            return wrapper;
          }
        }
        if (editor.parentElement) {
          editor.parentElement.insertBefore(wrapper, editor);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const msgs = Array.from(document.querySelectorAll(".bubble .message, .Message .text-content")).slice(-8);
        return msgs.map(m => {
          const isOut = Boolean(m.closest(".is-out, .own"));
          return `${isOut ? "You" : "Them"}: ${cleanInvisibleText(m.innerText || m.textContent || "").trim()}`;
        }).filter(Boolean).join("\n").slice(-2200);
      }
    },

    // 6. LinkedIn Messaging
    {
      id: "linkedin",
      appName: "LinkedIn",
      channel: "chat",
      accent: "#0A66C2",
      matches: (host) => host === "www.linkedin.com" || host === "linkedin.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('.msg-form__contenteditable[contenteditable="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const form = editor.closest("form.msg-form, .msg-form") || editor.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-linkedin";
        wrapper.setAttribute("data-zw-slot", "linkedin");
        wrapper.appendChild(btn);

        const leftActions = form ? form.querySelector(".msg-form__left-actions") : null;
        if (leftActions) {
          leftActions.appendChild(wrapper);
          return wrapper;
        }
        if (editor.parentElement) {
          editor.parentElement.appendChild(wrapper);
          return wrapper;
        }
        return null;
      },
      getThreadContext: (editor) => {
        const thread = editor?.closest(".msg-overlay-conversation-bubble, .msg-thread") || document;
        const items = Array.from(thread.querySelectorAll(".msg-s-event-listitem__body")).slice(-8);
        return items.map(el => cleanInvisibleText(el.innerText || el.textContent || "").trim()).filter(Boolean).join("\n").slice(-2200);
      }
    },

    // 7. Slack
    {
      id: "slack",
      appName: "Slack",
      channel: "chat",
      accent: "#1264A3",
      matches: (host) => host.endsWith(".slack.com") || host === "app.slack.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('[data-qa="message_input"] .ql-editor[contenteditable="true"], [data-qa="texty_input"] .ql-editor[contenteditable="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const composer = editor.closest('[data-qa="message_input"], .c-wysiwyg_container') || editor.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-slack";
        wrapper.setAttribute("data-zw-slot", "slack");
        wrapper.appendChild(btn);

        const footerBar = composer ? composer.querySelector('.c-wysiwyg_container__footer, [data-qa="texty_composer_buttons"]') : null;
        if (footerBar) {
          footerBar.insertBefore(wrapper, footerBar.firstChild);
          return wrapper;
        }
        if (editor.parentElement) {
          editor.parentElement.appendChild(wrapper);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const msgs = Array.from(document.querySelectorAll('[data-qa="message-text"], .p-rich_text_section')).slice(-8);
        return msgs.map(el => cleanInvisibleText(el.innerText || el.textContent || "").trim()).filter(Boolean).join("\n").slice(-2200);
      }
    },

    // 8. Microsoft Teams
    {
      id: "teams",
      appName: "Microsoft Teams",
      channel: "chat",
      accent: "#5B5FC7",
      matches: (host) => host === "teams.microsoft.com" || host === "teams.live.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('[data-tid="ckeditor"][contenteditable="true"], div[role="textbox"][contenteditable="true"][aria-label*="Type a" i]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const container = editor.closest('[data-tid="message-pane-footer"], form') || editor.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-teams";
        wrapper.setAttribute("data-zw-slot", "teams");
        wrapper.appendChild(btn);

        const toolbar = container ? container.querySelector('[data-tid="newMessageCommands"], [role="toolbar"]') : null;
        if (toolbar) {
          toolbar.insertBefore(wrapper, toolbar.firstChild);
          return wrapper;
        }
        if (editor.parentElement) {
          editor.parentElement.insertBefore(wrapper, editor);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const msgs = Array.from(document.querySelectorAll('[data-tid="chat-pane-message"]')).slice(-8);
        return msgs.map(el => cleanInvisibleText(el.innerText || el.textContent || "").trim()).filter(Boolean).join("\n").slice(-2200);
      }
    },

    // 9. Discord
    {
      id: "discord",
      appName: "Discord",
      channel: "chat",
      accent: "#5865F2",
      matches: (host) => host === "discord.com" || host === "ptb.discord.com" || host === "canary.discord.com",
      findEditors: () => {
        const candidates = document.querySelectorAll('div[role="textbox"][data-slate-editor="true"]');
        return Array.from(candidates).filter(isElementVisible);
      },
      mountButton: (editor, btn) => {
        const form = editor.closest("form") || editor.parentElement;
        const wrapper = document.createElement("div");
        wrapper.className = "zw-inline-wand-slot zw-slot-discord";
        wrapper.setAttribute("data-zw-slot", "discord");
        wrapper.appendChild(btn);

        const inner = editor.closest('[class*="scrollableContainer"], [class*="channelTextArea"]') || form;
        if (inner) {
          const flexRow = findCommonFlexRow(inner.querySelector('button[aria-label*="Attach" i], button[class*="attachButton"]'), editor, inner);
          if (flexRow) {
            const branch = findDirectChildContaining(flexRow, editor);
            if (branch) {
              flexRow.insertBefore(wrapper, branch);
              return wrapper;
            }
          }
        }
        if (editor.parentElement) {
          editor.parentElement.insertBefore(wrapper, editor);
          return wrapper;
        }
        return null;
      },
      getThreadContext: () => {
        const msgs = Array.from(document.querySelectorAll('[id^="message-content-"]')).slice(-8);
        return msgs.map(el => cleanInvisibleText(el.innerText || el.textContent || "").trim()).filter(Boolean).join("\n").slice(-2200);
      }
    }
  ];

  function getMatchedAdapter() {
    const host = (window.location.hostname || "").toLowerCase();
    return SITE_ADAPTERS.find(a => a.matches(host)) || null;
  }

  function getUniversalAdapter() {
    const host = (window.location.hostname || "").toLowerCase();
    const isEmailSite = /mail|proton|zoho|fastmail|roundcube|webmail|inbox/i.test(host);
    return {
      id: "universal",
      appName: isEmailSite ? "Email" : (document.title ? document.title.split(" - ")[0].slice(0, 24) : "Web"),
      channel: isEmailSite ? "email" : "chat",
      accent: isEmailSite ? "#1A73E8" : "#8B5CF6",
      getThreadContext: () => ""
    };
  }

  function isHostEnabled() {
    if (isZenWriteApp()) return false;
    const host = (window.location.hostname || "").toLowerCase();
    if (Array.isArray(settings.disabledHosts) && settings.disabledHosts.includes(host)) {
      return false;
    }
    return true;
  }

  // =========================================================================
  // 3. SHADOW DOM PORTAL (Zero CSS Leakage, Zero Overflow Clipping)
  // =========================================================================

  let portalHost = null;
  let portalShadow = null;
  let popoverEl = null;
  let floatingWandEl = null;
  let undoToastEl = null;

  function ensurePortal() {
    if (portalHost && portalHost.isConnected && portalShadow) return portalShadow;

    portalHost = document.createElement("div");
    portalHost.id = "zenwrite-inline-portal-host";
    portalHost.style.cssText = "all: initial; position: fixed; top: 0; left: 0; width: 0; height: 0; z-index: 2147483647; pointer-events: none;";
    portalShadow = portalHost.attachShadow({ mode: "open" });

    const style = document.createElement("style");
    style.textContent = `
      :host {
        all: initial;
        font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
      }
      * { box-sizing: border-box; }

      .zw-popover {
        position: fixed;
        pointer-events: auto;
        font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
        min-width: 244px;
        max-width: 348px;
        border-radius: 12px;
        padding: 8px 0;
        opacity: 0;
        transform: translateY(6px) scale(0.98);
        transition: opacity 0.14s ease, transform 0.14s ease;
        user-select: none;
        --zw-bg: #1F2326;
        --zw-bg-hover: rgba(255, 255, 255, 0.08);
        --zw-surface: #16191B;
        --zw-border: rgba(255, 255, 255, 0.09);
        --zw-text: #F2F4F5;
        --zw-text-muted: rgba(255, 255, 255, 0.42);
        --zw-text-soft: rgba(255, 255, 255, 0.65);
        --zw-divider: rgba(255, 255, 255, 0.09);
        --zw-shadow: 0 12px 34px rgba(0, 0, 0, 0.52), 0 2px 8px rgba(0, 0, 0, 0.32);
        --zw-accent: #00A884;
        --zw-accent-fg: #FFFFFF;
        background: var(--zw-bg);
        border: 1px solid var(--zw-border);
        box-shadow: var(--zw-shadow);
        color: var(--zw-text);
      }

      .zw-popover.zw-light {
        --zw-bg: #FFFFFF;
        --zw-bg-hover: rgba(15, 23, 42, 0.06);
        --zw-surface: #F6F8FA;
        --zw-border: rgba(15, 23, 42, 0.10);
        --zw-text: #111B21;
        --zw-text-muted: rgba(17, 27, 33, 0.36);
        --zw-text-soft: rgba(17, 27, 33, 0.64);
        --zw-divider: rgba(15, 23, 42, 0.09);
        --zw-shadow: 0 12px 32px rgba(15, 23, 42, 0.16), 0 2px 8px rgba(15, 23, 42, 0.08);
      }

      .zw-popover.zw-open {
        opacity: 1;
        transform: translateY(0) scale(1);
      }

      .zw-menu-list {
        display: flex;
        flex-direction: column;
      }

      .zw-menu-item {
        appearance: none;
        border: none;
        background: transparent;
        color: var(--zw-text);
        font-family: inherit;
        font-size: 14.5px;
        font-weight: 400;
        line-height: 1.35;
        text-align: left;
        padding: 10px 20px;
        cursor: pointer;
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 10px;
        transition: background-color 0.12s ease;
        width: 100%;
      }

      .zw-menu-item.zw-primary-item {
        font-weight: 500;
      }

      .zw-menu-item:hover:not(:disabled) {
        background-color: var(--zw-bg-hover);
      }

      .zw-menu-item:disabled {
        color: var(--zw-text-muted);
        cursor: default;
      }

      .zw-menu-item .zw-chevron {
        font-size: 12px;
        opacity: 0.6;
      }

      .zw-divider {
        height: 1px;
        background: var(--zw-divider);
        margin: 6px 14px;
      }

      .zw-lang-grid {
        display: flex;
        flex-wrap: wrap;
        gap: 6px;
        padding: 6px 16px 10px;
      }

      .zw-lang-chip {
        appearance: none;
        border: 1px solid var(--zw-border);
        background: var(--zw-surface);
        color: var(--zw-text);
        font-family: inherit;
        font-size: 12px;
        padding: 5px 9px;
        border-radius: 999px;
        cursor: pointer;
        transition: all 0.12s ease;
      }

      .zw-lang-chip:hover {
        border-color: var(--zw-accent);
        background: var(--zw-bg-hover);
      }

      .zw-custom-row {
        padding: 8px 14px 10px;
        display: flex;
        gap: 6px;
        align-items: center;
      }

      .zw-input {
        flex: 1;
        min-width: 0;
        background: var(--zw-surface);
        color: var(--zw-text);
        border: 1px solid var(--zw-border);
        border-radius: 8px;
        padding: 7px 10px;
        font-family: inherit;
        font-size: 13px;
        outline: none;
      }

      .zw-input:focus {
        border-color: var(--zw-accent);
      }

      .zw-input::placeholder {
        color: var(--zw-text-muted);
      }

      .zw-brand-foot {
        display: flex;
        align-items: center;
        justify-content: space-between;
        padding: 6px 20px 2px;
        font-size: 11px;
        color: var(--zw-text-muted);
        letter-spacing: 0.01em;
      }

      /* Result / Preview Mode */
      .zw-panel {
        width: 336px;
        max-width: calc(100vw - 24px);
        padding: 12px 14px;
        display: flex;
        flex-direction: column;
        gap: 10px;
      }

      .zw-panel-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
      }

      .zw-panel-left {
        display: flex;
        align-items: center;
        gap: 6px;
        min-width: 0;
      }

      .zw-icon-btn {
        appearance: none;
        border: none;
        background: transparent;
        color: var(--zw-text-soft);
        width: 26px;
        height: 26px;
        border-radius: 50%;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        cursor: pointer;
        font-size: 15px;
        line-height: 1;
        padding: 0;
      }

      .zw-icon-btn:hover {
        background: var(--zw-bg-hover);
        color: var(--zw-text);
      }

      .zw-panel-title {
        font-size: 13px;
        font-weight: 600;
        color: var(--zw-text);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }

      .zw-channel-pill {
        font-size: 10.5px;
        color: var(--zw-text-soft);
        background: var(--zw-surface);
        border: 1px solid var(--zw-border);
        padding: 2px 7px;
        border-radius: 999px;
      }

      .zw-context-hint {
        font-size: 11px;
        color: var(--zw-text-soft);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
        padding: 0 2px;
      }

      .zw-preview-box {
        background: var(--zw-surface);
        border: 1px solid var(--zw-border);
        border-radius: 10px;
        padding: 10px 12px;
        font-size: 13.5px;
        line-height: 1.48;
        color: var(--zw-text);
        white-space: pre-wrap;
        word-break: break-word;
        max-height: 220px;
        overflow-y: auto;
        user-select: text;
      }

      .zw-shimmer-wrap {
        display: flex;
        flex-direction: column;
        gap: 8px;
        padding: 10px 4px;
      }

      .zw-shimmer-line {
        height: 10px;
        border-radius: 6px;
        background: linear-gradient(90deg, var(--zw-surface) 25%, var(--zw-bg-hover) 50%, var(--zw-surface) 75%);
        background-size: 200% 100%;
        animation: zw-shimmer 1.25s infinite linear;
      }

      .zw-shimmer-line.short { width: 62%; }
      .zw-shimmer-line.med { width: 84%; }

      .zw-loading-label {
        font-size: 12px;
        color: var(--zw-text-soft);
        margin-top: 2px;
      }

      @keyframes zw-shimmer {
        0% { background-position: 200% 0; }
        100% { background-position: -200% 0; }
      }

      .zw-error-box {
        background: rgba(239, 68, 68, 0.12);
        border: 1px solid rgba(239, 68, 68, 0.28);
        color: #F87171;
        border-radius: 9px;
        padding: 10px 12px;
        font-size: 12.5px;
        line-height: 1.45;
      }

      .zw-light .zw-error-box {
        color: #B91C1C;
        background: rgba(239, 68, 68, 0.08);
      }

      .zw-panel-actions {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
      }

      .zw-btn-group {
        display: flex;
        align-items: center;
        gap: 6px;
      }

      .zw-btn {
        appearance: none;
        border: 1px solid var(--zw-border);
        background: var(--zw-surface);
        color: var(--zw-text);
        font-family: inherit;
        font-size: 12.5px;
        font-weight: 500;
        padding: 6px 11px;
        border-radius: 8px;
        cursor: pointer;
        transition: all 0.12s ease;
        display: inline-flex;
        align-items: center;
        gap: 5px;
      }

      .zw-btn:hover {
        background: var(--zw-bg-hover);
      }

      .zw-btn-primary {
        background: var(--zw-accent);
        border-color: var(--zw-accent);
        color: var(--zw-accent-fg);
        font-weight: 600;
        padding: 6px 14px;
      }

      .zw-btn-primary:hover {
        filter: brightness(1.08);
        background: var(--zw-accent);
      }

      /* Universal Floating Wand (only on generic non-adapted sites) */
      .zw-floating-wand {
        position: fixed;
        pointer-events: auto;
        width: 30px;
        height: 30px;
        border-radius: 50%;
        border: 1px solid rgba(139, 92, 246, 0.35);
        background: rgba(24, 24, 28, 0.92);
        color: #E2E4E9;
        display: none;
        align-items: center;
        justify-content: center;
        cursor: pointer;
        box-shadow: 0 4px 14px rgba(0, 0, 0, 0.28);
        transition: transform 0.14s ease, box-shadow 0.14s ease, background-color 0.14s ease;
        padding: 0;
      }

      .zw-floating-wand.zw-light {
        background: rgba(255, 255, 255, 0.95);
        color: #334155;
        border-color: rgba(15, 23, 42, 0.14);
        box-shadow: 0 3px 10px rgba(15, 23, 42, 0.14);
      }

      .zw-floating-wand:hover {
        transform: scale(1.06);
      }

      .zw-floating-wand.zw-active {
        box-shadow: 0 0 0 2px var(--zw-accent, #8B5CF6);
      }

      .zw-floating-wand svg {
        width: 16px;
        height: 16px;
      }

      /* Subtle Post-Insert Undo Toast */
      .zw-undo-toast {
        position: fixed;
        pointer-events: auto;
        font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
        display: none;
        align-items: center;
        gap: 10px;
        background: #1F2326;
        color: #F2F4F5;
        border: 1px solid rgba(255, 255, 255, 0.1);
        border-radius: 999px;
        padding: 6px 12px 6px 14px;
        font-size: 12.5px;
        box-shadow: 0 8px 24px rgba(0, 0, 0, 0.38);
      }

      .zw-undo-toast.zw-light {
        background: #FFFFFF;
        color: #111B21;
        border-color: rgba(15, 23, 42, 0.12);
        box-shadow: 0 8px 24px rgba(15, 23, 42, 0.16);
      }

      .zw-undo-btn {
        appearance: none;
        border: none;
        background: transparent;
        color: var(--zw-accent, #00A884);
        font-family: inherit;
        font-size: 12.5px;
        font-weight: 600;
        cursor: pointer;
        padding: 2px 4px;
      }

      .zw-undo-btn:hover {
        text-decoration: underline;
      }
    `;
    portalShadow.appendChild(style);

    popoverEl = document.createElement("div");
    popoverEl.className = "zw-popover";
    popoverEl.style.display = "none";
    popoverEl.setAttribute("role", "menu");
    portalShadow.appendChild(popoverEl);

    floatingWandEl = document.createElement("button");
    floatingWandEl.type = "button";
    floatingWandEl.className = "zw-floating-wand";
    floatingWandEl.title = "ZenWrite AI";
    floatingWandEl.setAttribute("aria-label", "ZenWrite AI Writing Assistant");
    floatingWandEl.innerHTML = WAND_SVG;
    floatingWandEl.addEventListener("mousedown", (e) => e.preventDefault());
    floatingWandEl.addEventListener("click", (e) => {
      e.preventDefault();
      e.stopPropagation();
      if (!universalFloatingState.editor) return;
      const adapter = getUniversalAdapter();
      togglePopover(universalFloatingState.editor, floatingWandEl, adapter);
    });
    portalShadow.appendChild(floatingWandEl);

    undoToastEl = document.createElement("div");
    undoToastEl.className = "zw-undo-toast";
    portalShadow.appendChild(undoToastEl);

    (document.body || document.documentElement).appendChild(portalHost);
    return portalShadow;
  }

  // =========================================================================
  // 4. POPOVER POSITIONING & RENDERING
  // =========================================================================

  function positionPopover(anchorBtn) {
    if (!popoverEl || !anchorBtn) return;
    const rect = anchorBtn.getBoundingClientRect();
    const popRect = popoverEl.getBoundingClientRect();
    const margin = 10;

    // Default: directly above the wand icon, aligned smoothly with the wand (clamped within viewport)
    let left = rect.left - 16;
    if (left + popRect.width > window.innerWidth - margin) {
      left = window.innerWidth - popRect.width - margin;
    }
    if (left < margin) left = margin;

    let top = rect.top - popRect.height - 10;
    if (top < margin) {
      // Flip below if insufficient room above
      top = rect.bottom + 10;
    }
    if (top + popRect.height > window.innerHeight - margin) {
      top = Math.max(margin, window.innerHeight - popRect.height - margin);
    }

    popoverEl.style.left = `${Math.round(left)}px`;
    popoverEl.style.top = `${Math.round(top)}px`;
  }

  function setButtonActiveState(btn, active, accent) {
    if (!btn) return;
    if (btn === floatingWandEl) {
      btn.style.setProperty("--zw-accent", accent || "#8B5CF6");
      btn.classList.toggle("zw-active", active);
      return;
    }
    btn.style.setProperty("--zw-wand-accent", accent || "#00A884");
    btn.classList.toggle("zw-wand-active", active);
    btn.setAttribute("aria-expanded", active ? "true" : "false");
  }

  function closePopover() {
    if (activePopoverState && activePopoverState.button) {
      setButtonActiveState(activePopoverState.button, false, activePopoverState.adapter?.accent);
    }
    activePopoverState = null;
    if (popoverEl) {
      popoverEl.classList.remove("zw-open");
      popoverEl.style.display = "none";
      popoverEl.innerHTML = "";
    }
  }

  function showUndoToast(anchorBtn, editor, adapter, previousText) {
    ensurePortal();
    lastUndoRecord = { editor, adapter, previousText };
    if (undoToastTimer) clearTimeout(undoToastTimer);

    const isDark = detectDarkTheme(editor);
    undoToastEl.className = `zw-undo-toast${isDark ? "" : " zw-light"}`;
    undoToastEl.style.setProperty("--zw-accent", adapter?.accent || "#00A884");
    undoToastEl.innerHTML = `<span>✨ Message updated</span><button type="button" class="zw-undo-btn">Undo</button>`;
    undoToastEl.style.display = "flex";

    const positionToast = () => {
      if (!undoToastEl || undoToastEl.style.display === "none") return;
      const anchorRect = anchorBtn.getBoundingClientRect();
      const editorRect = editor && editor.isConnected ? editor.getBoundingClientRect() : anchorRect;
      const topBoundary = Math.min(anchorRect.top, editorRect.top);
      const toastRect = undoToastEl.getBoundingClientRect();
      const left = Math.max(10, Math.min(anchorRect.left, window.innerWidth - toastRect.width - 10));
      const top = Math.max(10, topBoundary - toastRect.height - 16);
      undoToastEl.style.left = `${Math.round(left)}px`;
      undoToastEl.style.top = `${Math.round(top)}px`;
    };

    positionToast();
    // Re-position after async Lexical/React multi-line compose bar expansion
    requestAnimationFrame(() => requestAnimationFrame(positionToast));

    const undoBtn = undoToastEl.querySelector(".zw-undo-btn");
    if (undoBtn) {
      undoBtn.onclick = (e) => {
        e.preventDefault();
        e.stopPropagation();
        if (lastUndoRecord) {
          writeTextToEditor(lastUndoRecord.editor, lastUndoRecord.previousText);
          lastUndoRecord = null;
        }
        undoToastEl.style.display = "none";
      };
    }

    undoToastTimer = setTimeout(() => {
      if (undoToastEl) undoToastEl.style.display = "none";
    }, 4500);
  }

  function togglePopover(editor, button, adapter) {
    if (activePopoverState && activePopoverState.button === button) {
      closePopover();
      return;
    }
    closePopover();
    ensurePortal();
    if (undoToastEl) undoToastEl.style.display = "none";
    if (undoToastTimer) clearTimeout(undoToastTimer);

    const isDark = detectDarkTheme(editor);
    popoverEl.className = `zw-popover${isDark ? "" : " zw-light"}`;
    popoverEl.style.setProperty("--zw-accent", adapter.accent || "#00A884");

    activePopoverState = {
      editor,
      button,
      adapter,
      mode: "menu",
      showTranslate: false,
      showCustom: false,
      action: null,
      actionLabel: "",
      resultText: "",
      originalText: getEditorText(editor),
      lastSteer: "",
      targetLanguage: ""
    };

    setButtonActiveState(button, true, adapter.accent);
    renderPopoverMenu();
  }

  function renderPopoverMenu() {
    if (!activePopoverState || !popoverEl) return;
    const { editor, button, adapter, showTranslate, showCustom } = activePopoverState;
    const currentText = getEditorText(editor);
    const hasText = currentText.length > 0;
    activePopoverState.originalText = currentText;
    activePopoverState.mode = "menu";

    popoverEl.innerHTML = "";
    const list = document.createElement("div");
    list.className = "zw-menu-list";

    // Render exact 8 items matching the uploaded screenshot
    CORE_MENU_ACTIONS.forEach((item) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = `zw-menu-item${item.id === "write-reply" ? " zw-primary-item" : ""}`;
      btn.setAttribute("role", "menuitem");
      btn.setAttribute("data-action", item.id);
      btn.textContent = item.label;

      if (item.requiresText && !hasText) {
        btn.disabled = true;
      } else {
        btn.addEventListener("click", (e) => {
          e.preventDefault();
          e.stopPropagation();
          executeInlineAction(item.id, item.label);
        });
      }
      list.appendChild(btn);
    });

    // Subtle divider + compact Translate & Custom instruction
    const divider = document.createElement("div");
    divider.className = "zw-divider";
    list.appendChild(divider);

    const translateBtn = document.createElement("button");
    translateBtn.type = "button";
    translateBtn.className = "zw-menu-item";
    translateBtn.setAttribute("role", "menuitem");
    translateBtn.innerHTML = `<span>Translate</span><span class="zw-chevron">${showTranslate ? "▾" : "▸"}</span>`;
    if (!hasText) {
      translateBtn.disabled = true;
    } else {
      translateBtn.addEventListener("click", (e) => {
        e.preventDefault();
        e.stopPropagation();
        activePopoverState.showTranslate = !activePopoverState.showTranslate;
        activePopoverState.showCustom = false;
        renderPopoverMenu();
      });
    }
    list.appendChild(translateBtn);

    if (showTranslate && hasText) {
      const grid = document.createElement("div");
      grid.className = "zw-lang-grid";
      TRANSLATE_LANGUAGES.forEach(lang => {
        const chip = document.createElement("button");
        chip.type = "button";
        chip.className = "zw-lang-chip";
        chip.textContent = lang;
        chip.addEventListener("click", (e) => {
          e.preventDefault();
          e.stopPropagation();
          executeInlineAction("translate", `Translate to ${lang}`, { targetLanguage: lang });
        });
        grid.appendChild(chip);
      });
      list.appendChild(grid);
    }

    const customBtn = document.createElement("button");
    customBtn.type = "button";
    customBtn.className = "zw-menu-item";
    customBtn.setAttribute("role", "menuitem");
    customBtn.innerHTML = `<span>Custom instruction...</span><span class="zw-chevron">${showCustom ? "▾" : "▸"}</span>`;
    customBtn.addEventListener("click", (e) => {
      e.preventDefault();
      e.stopPropagation();
      activePopoverState.showCustom = !activePopoverState.showCustom;
      activePopoverState.showTranslate = false;
      renderPopoverMenu();
      const input = popoverEl.querySelector(".zw-custom-input");
      if (input) input.focus();
    });
    list.appendChild(customBtn);

    if (showCustom) {
      const row = document.createElement("div");
      row.className = "zw-custom-row";
      const input = document.createElement("input");
      input.type = "text";
      input.className = "zw-input zw-custom-input";
      input.placeholder = hasText ? "e.g. politely decline, add bullet points..." : "e.g. ask to reschedule to Friday...";
      const goBtn = document.createElement("button");
      goBtn.type = "button";
      goBtn.className = "zw-btn zw-btn-primary";
      goBtn.textContent = "Go";

      const submitCustom = () => {
        const instruction = input.value.trim();
        if (!instruction) return;
        executeInlineAction("custom", "Custom instruction", { customInstruction: instruction });
      };

      goBtn.addEventListener("click", (e) => {
        e.preventDefault();
        e.stopPropagation();
        submitCustom();
      });
      input.addEventListener("keydown", (e) => {
        if (e.key === "Enter") {
          e.preventDefault();
          submitCustom();
        } else if (e.key === "Escape") {
          closePopover();
        }
      });

      row.appendChild(input);
      row.appendChild(goBtn);
      list.appendChild(row);
    }

    const foot = document.createElement("div");
    foot.className = "zw-brand-foot";
    foot.innerHTML = `<span>✨ ZenWrite AI</span><span>${adapter.appName}</span>`;
    list.appendChild(foot);

    popoverEl.appendChild(list);
    popoverEl.style.display = "block";
    positionPopover(button);
    requestAnimationFrame(() => {
      if (popoverEl) popoverEl.classList.add("zw-open");
    });
  }

  function renderLoadingPanel(actionLabel) {
    if (!activePopoverState || !popoverEl) return;
    const { button, adapter } = activePopoverState;
    activePopoverState.mode = "loading";

    popoverEl.innerHTML = `
      <div class="zw-panel">
        <div class="zw-panel-header">
          <div class="zw-panel-left">
            <button type="button" class="zw-icon-btn zw-back-btn" title="Back">←</button>
            <span class="zw-panel-title">${escapeHtml(actionLabel)}</span>
            <span class="zw-channel-pill">${escapeHtml(adapter.appName)}</span>
          </div>
          <button type="button" class="zw-icon-btn zw-close-btn" title="Close">×</button>
        </div>
        <div class="zw-shimmer-wrap">
          <div class="zw-shimmer-line"></div>
          <div class="zw-shimmer-line med"></div>
          <div class="zw-shimmer-line short"></div>
          <div class="zw-loading-label">✨ Crafting for ${escapeHtml(adapter.appName)}...</div>
        </div>
      </div>
    `;

    popoverEl.querySelector(".zw-back-btn").onclick = () => renderPopoverMenu();
    popoverEl.querySelector(".zw-close-btn").onclick = () => closePopover();
    popoverEl.style.display = "block";
    positionPopover(button);
    popoverEl.classList.add("zw-open");
  }

  function renderResultPanel({ ok, text, error, code }) {
    if (!activePopoverState || !popoverEl) return;
    const { editor, button, adapter, action, actionLabel, originalText, lastSteer } = activePopoverState;
    activePopoverState.mode = "result";
    activePopoverState.resultText = text || "";

    const primaryVerb = originalText && action !== "write-reply" ? "Replace" : (originalText ? "Replace" : "Insert");

    if (!ok) {
      const isMissingKey = code === "API_KEY_MISSING";
      popoverEl.innerHTML = `
        <div class="zw-panel">
          <div class="zw-panel-header">
            <div class="zw-panel-left">
              <button type="button" class="zw-icon-btn zw-back-btn" title="Back">←</button>
              <span class="zw-panel-title">${escapeHtml(actionLabel)}</span>
            </div>
            <button type="button" class="zw-icon-btn zw-close-btn" title="Close">×</button>
          </div>
          <div class="zw-error-box">${escapeHtml(error || "Something went wrong.")}</div>
          <div class="zw-panel-actions">
            <button type="button" class="zw-btn zw-back-btn-2">Back</button>
            ${isMissingKey
              ? `<button type="button" class="zw-btn zw-btn-primary zw-settings-btn">Open Settings</button>`
              : `<button type="button" class="zw-btn zw-btn-primary zw-retry-btn">Try again</button>`
            }
          </div>
        </div>
      `;

      popoverEl.querySelector(".zw-back-btn").onclick = () => renderPopoverMenu();
      popoverEl.querySelector(".zw-back-btn-2").onclick = () => renderPopoverMenu();
      popoverEl.querySelector(".zw-close-btn").onclick = () => closePopover();

      const settingsBtn = popoverEl.querySelector(".zw-settings-btn");
      if (settingsBtn) {
        settingsBtn.onclick = () => {
          safeSendMessage({ type: "OPEN_EXTENSION_SETTINGS" });
          closePopover();
        };
      }
      const retryBtn = popoverEl.querySelector(".zw-retry-btn");
      if (retryBtn) {
        retryBtn.onclick = () => executeInlineAction(action, actionLabel, {
          customInstruction: lastSteer,
          targetLanguage: activePopoverState.targetLanguage,
          regenerate: true
        });
      }

      positionPopover(button);
      return;
    }

    const replyHint = (action === "write-reply" && activePopoverState.contextSummary)
      ? `<div class="zw-context-hint" title="${escapeAttr(activePopoverState.contextSummary)}">↳ ${escapeHtml(activePopoverState.contextSummary)}</div>`
      : "";

    popoverEl.innerHTML = `
      <div class="zw-panel">
        <div class="zw-panel-header">
          <div class="zw-panel-left">
            <button type="button" class="zw-icon-btn zw-back-btn" title="Back">←</button>
            <span class="zw-panel-title">${escapeHtml(actionLabel)}</span>
            <span class="zw-channel-pill">${escapeHtml(adapter.appName)}</span>
          </div>
          <button type="button" class="zw-icon-btn zw-close-btn" title="Close">×</button>
        </div>
        ${replyHint}
        <div class="zw-preview-box"></div>
        <div class="zw-custom-row" style="padding: 0;">
          <input type="text" class="zw-input zw-steer-input" placeholder="${escapeAttr(action === "write-reply" ? "Add note (e.g. share by 5pm)..." : "Refine (e.g. more casual)...")}" value="${escapeAttr(lastSteer)}">
        </div>
        <div class="zw-panel-actions">
          <div class="zw-btn-group">
            <button type="button" class="zw-btn zw-retry-btn" title="Regenerate">↻ Retry</button>
            <button type="button" class="zw-btn zw-copy-btn" title="Copy to clipboard">Copy</button>
          </div>
          <button type="button" class="zw-btn zw-btn-primary zw-apply-btn">${primaryVerb}</button>
        </div>
      </div>
    `;

    popoverEl.querySelector(".zw-preview-box").textContent = text;
    popoverEl.querySelector(".zw-back-btn").onclick = () => renderPopoverMenu();
    popoverEl.querySelector(".zw-close-btn").onclick = () => closePopover();

    const steerInput = popoverEl.querySelector(".zw-steer-input");
    if (steerInput) {
      steerInput.addEventListener("keydown", (e) => {
        if (e.key === "Enter") {
          e.preventDefault();
          const direction = steerInput.value.trim();
          if (!direction) return;
          if (action === "write-reply") {
            executeInlineAction("write-reply", "Write a reply", { customInstruction: direction, regenerate: true });
          } else {
            executeInlineAction("custom", "Refined message", {
              customInstruction: direction,
              overrideDraft: text,
              regenerate: true
            });
          }
        } else if (e.key === "Escape") {
          closePopover();
        }
      });
    }

    popoverEl.querySelector(".zw-retry-btn").onclick = () => {
      const direction = steerInput ? steerInput.value.trim() : lastSteer;
      executeInlineAction(action, actionLabel, {
        customInstruction: direction,
        targetLanguage: activePopoverState.targetLanguage,
        regenerate: true
      });
    };

    const copyBtn = popoverEl.querySelector(".zw-copy-btn");
    copyBtn.onclick = async () => {
      try {
        await navigator.clipboard.writeText(text);
        copyBtn.textContent = "Copied!";
        setTimeout(() => { if (copyBtn) copyBtn.textContent = "Copy"; }, 1400);
      } catch (e) {}
    };

    popoverEl.querySelector(".zw-apply-btn").onclick = () => {
      const prevText = getEditorText(editor);
      const written = writeTextToEditor(editor, text);
      closePopover();
      if (written && prevText !== text) {
        showUndoToast(button, editor, adapter, prevText);
      }
    };

    positionPopover(button);
  }

  function executeInlineAction(actionId, actionLabel, opts = {}) {
    if (!activePopoverState) return;
    const { editor, adapter } = activePopoverState;
    activePopoverState.action = actionId;
    activePopoverState.actionLabel = actionLabel;
    activePopoverState.lastSteer = opts.customInstruction || "";
    activePopoverState.targetLanguage = opts.targetLanguage || "";

    const draftText = opts.overrideDraft !== undefined ? opts.overrideDraft : getEditorText(editor);
    const threadContext = typeof adapter.getThreadContext === "function" ? adapter.getThreadContext(editor) : "";

    // Build a concise 1-line summary of the detected context for Write a reply transparency
    let contextSummary = "";
    if (actionId === "write-reply" && threadContext) {
      const unansweredMatch = threadContext.match(/LATEST UNANSWERED INCOMING MESSAGE\(S\) TO REPLY TO:\n([\s\S]*?)(?:\n\nRecent conversation|$)/);
      const replyTargetMatch = threadContext.match(/SPECIFIC MESSAGE THE USER IS REPLYING TO:\n([^\n]+)/);
      if (replyTargetMatch && replyTargetMatch[1]) {
        contextSummary = `Replying to: ${replyTargetMatch[1].trim()}`;
      } else if (unansweredMatch && unansweredMatch[1]) {
        const items = unansweredMatch[1]
          .split("\n")
          .map(l => l.replace(/^-\s*[^:]+:\s*/, "").replace(/^\(replying to "[^"]*"\)\s*/i, "").trim())
          .filter(Boolean);
        contextSummary = `Replying to: ${items.join(" · ")}`;
      } else {
        const lines = threadContext.split("\n").map(s => s.trim()).filter(Boolean);
        contextSummary = `Context: ${lines[lines.length - 1] || ""}`;
      }
      if (contextSummary.length > 96) contextSummary = contextSummary.slice(0, 93) + "...";
    }
    activePopoverState.contextSummary = contextSummary;

    renderLoadingPanel(actionLabel);

    const requestToken = activePopoverState;
    safeSendMessage({
      type: "RUN_INLINE_AI",
      action: actionId,
      draftText,
      threadContext,
      channel: adapter.channel,
      appName: adapter.appName,
      customInstruction: opts.customInstruction || "",
      targetLanguage: opts.targetLanguage || "",
      regenerate: Boolean(opts.regenerate)
    }).then((response) => {
      // Guard against popover being closed or switched while waiting
      if (activePopoverState !== requestToken) return;
      if (response && response.__contextInvalidated) {
        renderResultPanel({
          ok: false,
          error: "ZenWrite AI was just updated or reloaded. Please refresh this tab (F5) once to reconnect."
        });
        return;
      }
      if (!response) {
        renderResultPanel({ ok: false, error: "No response from ZenWrite background service." });
        return;
      }
      renderResultPanel(response);
    });
  }

  function escapeHtml(str) {
    return String(str || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function escapeAttr(str) {
    return escapeHtml(str).replace(/'/g, "&#39;");
  }

  // =========================================================================
  // 5. BUTTON MOUNTING & LIFECYCLE OBSERVER
  // =========================================================================

  function createInlineWandButton(editor, adapter) {
    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = `zw-inline-wand-btn zw-wand-${adapter.id}`;
    btn.title = "ZenWrite AI";
    btn.setAttribute("aria-label", "ZenWrite AI Writing Assistant");
    btn.setAttribute("aria-haspopup", "menu");
    btn.setAttribute("aria-expanded", "false");
    btn.style.setProperty("--zw-wand-accent", adapter.accent || "#00A884");
    btn.innerHTML = WAND_SVG;

    const isDark = detectDarkTheme(editor);
    btn.classList.toggle("zw-theme-dark", isDark);
    btn.classList.toggle("zw-theme-light", !isDark);

    // Prevent stealing focus or collapsing selection inside WhatsApp / Gmail / Outlook editors
    btn.addEventListener("mousedown", (e) => {
      e.preventDefault();
    });

    btn.addEventListener("click", (e) => {
      e.preventDefault();
      e.stopPropagation();
      // Refresh light/dark theme dynamically in case user switched theme mid-session
      const darkNow = detectDarkTheme(editor);
      btn.classList.toggle("zw-theme-dark", darkNow);
      btn.classList.toggle("zw-theme-light", !darkNow);
      togglePopover(editor, btn, adapter);
    });

    return btn;
  }

  function scanAndMountAdapters() {
    scanScheduled = false;
    if (!isHostEnabled() || !settings.inlineWandEnabled) {
      cleanupAllMounted();
      return;
    }

    const adapter = getMatchedAdapter();
    if (!adapter) return;

    const editors = adapter.findEditors();
    editors.forEach((editor) => {
      const existing = mountedEditors.get(editor);
      if (existing && existing.button && existing.button.isConnected) {
        return;
      }

      // Clean up any stale slot attached to this editor's immediate container
      const btn = createInlineWandButton(editor, adapter);
      const wrapper = adapter.mountButton(editor, btn);
      if (wrapper) {
        mountedEditors.set(editor, { button: btn, wrapper, adapter });
      }
    });
  }

  function scheduleScan() {
    if (scanScheduled) return;
    scanScheduled = true;
    requestAnimationFrame(scanAndMountAdapters);
  }

  function cleanupAllMounted() {
    closePopover();
    document.querySelectorAll('[data-zw-slot]').forEach(el => el.remove());
    hideUniversalWand();
  }

  // =========================================================================
  // 6. UNIVERSAL FALLBACK WAND (Non-adapted Email / Messaging / Web Inputs)
  // =========================================================================

  function isEligibleUniversalField(el) {
    if (!el || el.nodeType !== 1 || !isElementVisible(el)) return false;
    if (typeof el.closest === "function" && el.closest("#zenwrite-overlay-modal, #zenwrite-inline-portal-host")) return false;
    if (el.tagName === "TEXTAREA") {
      const rect = el.getBoundingClientRect();
      return rect.width >= 160 && rect.height >= 44 && !el.readOnly && !el.disabled;
    }
    if (el.isContentEditable || (typeof el.getAttribute === "function" && el.getAttribute("contenteditable") === "true")) {
      const rect = el.getBoundingClientRect();
      const role = (typeof el.getAttribute === "function" ? (el.getAttribute("role") || "") : "").toLowerCase();
      if (role === "searchbox" || role === "combobox") return false;
      return rect.width >= 160 && rect.height >= 30;
    }
    return false;
  }

  function positionUniversalWand(editor) {
    if (!floatingWandEl || !editor || !editor.isConnected) return;
    const rect = editor.getBoundingClientRect();
    if (rect.width < 120 || rect.height < 24 || rect.bottom < 0 || rect.top > window.innerHeight) {
      hideUniversalWand();
      return;
    }
    const isDark = detectDarkTheme(editor);
    floatingWandEl.className = `zw-floating-wand${isDark ? "" : " zw-light"}${activePopoverState?.button === floatingWandEl ? " zw-active" : ""}`;
    floatingWandEl.style.left = `${Math.round(Math.min(window.innerWidth - 38, rect.right - 36))}px`;
    floatingWandEl.style.top = `${Math.round(Math.min(window.innerHeight - 38, rect.bottom - 36))}px`;
    floatingWandEl.style.display = "flex";
  }

  function hideUniversalWand() {
    universalFloatingState = { editor: null, visible: false };
    if (floatingWandEl) {
      floatingWandEl.style.display = "none";
      floatingWandEl.classList.remove("zw-active");
    }
  }

  document.addEventListener("focusin", (e) => {
    if (!isHostEnabled() || !settings.inlineWandEnabled || !settings.universalWandEnabled) return;
    if (getMatchedAdapter()) return; // Named apps use native inline toolbar slot
    const target = e.target;
    if (isEligibleUniversalField(target)) {
      ensurePortal();
      universalFloatingState = { editor: target, visible: true };
      positionUniversalWand(target);
    }
  }, true);

  document.addEventListener("focusout", () => {
    if (!universalFloatingState.visible) return;
    setTimeout(() => {
      if (activePopoverState && activePopoverState.button === floatingWandEl) return;
      const active = document.activeElement;
      if (active !== universalFloatingState.editor && !isEligibleUniversalField(active)) {
        hideUniversalWand();
      }
    }, 150);
  }, true);

  // =========================================================================
  // 7. GLOBAL DISMISSAL, REPOSITIONING & SETTINGS SYNC
  // =========================================================================

  document.addEventListener("mousedown", (e) => {
    if (!activePopoverState) return;
    const path = e.composedPath ? e.composedPath() : [e.target];
    if (path.includes(popoverEl) || path.includes(activePopoverState.button)) {
      return;
    }
    closePopover();
  }, true);

  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && activePopoverState) {
      closePopover();
    }
  }, true);

  window.addEventListener("resize", () => {
    if (activePopoverState) positionPopover(activePopoverState.button);
    if (universalFloatingState.visible && universalFloatingState.editor) {
      positionUniversalWand(universalFloatingState.editor);
    }
  }, { passive: true });

  window.addEventListener("scroll", () => {
    if (activePopoverState) positionPopover(activePopoverState.button);
    if (universalFloatingState.visible && universalFloatingState.editor) {
      positionUniversalWand(universalFloatingState.editor);
    }
  }, { passive: true, capture: true });

  // Load settings & watch for live changes from Extension Popup
  function loadSettingsAndStart() {
    if (!isRuntimeAlive()) return;
    safeSendMessage({ type: "GET_INLINE_SETTINGS" }).then((res) => {
      if (res && !res.__contextInvalidated && res.ok !== false) {
        settings = { ...settings, ...res };
      }
      scheduleScan();
    });

    try {
      if (chrome && chrome.storage && chrome.storage.onChanged) {
        chrome.storage.onChanged.addListener((changes, area) => {
          if (!isRuntimeAlive()) return;
          if (area !== "local") return;
          if (changes.inlineWandEnabled) settings.inlineWandEnabled = changes.inlineWandEnabled.newValue !== false;
          if (changes.universalWandEnabled) settings.universalWandEnabled = changes.universalWandEnabled.newValue !== false;
          if (changes.disabledHosts) settings.disabledHosts = changes.disabledHosts.newValue || [];
          if (!isHostEnabled() || !settings.inlineWandEnabled) {
            cleanupAllMounted();
          } else {
            scheduleScan();
          }
        });
      }
    } catch (e) {}
  }

  // Watch SPA route changes / chat switching (WhatsApp Web, Gmail, Outlook, LinkedIn, Slack, Telegram)
  const observer = new MutationObserver(() => {
    if (!isRuntimeAlive()) {
      observer.disconnect();
      return;
    }
    if (activePopoverState && (!activePopoverState.editor.isConnected || !activePopoverState.button.isConnected)) {
      closePopover();
    }
    if (getMatchedAdapter()) {
      scheduleScan();
    }
  });

  if (document.body) {
    observer.observe(document.body, { childList: true, subtree: true });
    loadSettingsAndStart();
  } else {
    document.addEventListener("DOMContentLoaded", () => {
      if (!document.body) return;
      observer.observe(document.body, { childList: true, subtree: true });
      loadSettingsAndStart();
    });
  }
})();
