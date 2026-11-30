using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using System.Windows.Forms;

namespace ZenWriteDesktop
{
    internal static class NativeMethods
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder strText, int maxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 0x0002;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOD_ALT = 0x0001;
        public const int WM_HOTKEY = 0x0312;
        public const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            var sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, 512);
            return sb.ToString();
        }

        public static string GetWindowClass(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            var sb = new StringBuilder(256);
            GetClassName(hWnd, sb, 256);
            return sb.ToString();
        }
    }

    internal class ContentIntelligenceProfile
    {
        public string DetectedLanguage { get; set; }
        public string DetectedRegister { get; set; }
        public string DetectedIntent { get; set; }
        public string RecommendedAction { get; set; }
        public List<string> ExtractedQuestionsAndPoints { get; set; }

        public ContentIntelligenceProfile()
        {
            DetectedLanguage = "Auto (Match Chat)";
            DetectedRegister = "Conversational";
            DetectedIntent = "General Message";
            RecommendedAction = "write-reply";
            ExtractedQuestionsAndPoints = new List<string>();
        }
    }

    internal class WhatsAppContextSnapshot
    {
        public IntPtr WindowHandle { get; set; }
        public NativeMethods.RECT WindowRect { get; set; }
        public Rectangle ComposeBoxRect { get; set; }
        public string ContactName { get; set; }
        public bool IsGroupChat { get; set; }
        public string DraftText { get; set; }
        public string QuotedReplyContext { get; set; }
        public string EarlierHistoryContext { get; set; }
        public string UnansweredIncomingBurst { get; set; }
        public string ThreadContext { get; set; }
        public string LatestIncomingSummary { get; set; }
        public bool IsWhatsApp { get; set; }
        public string AppName { get; set; }
        public ContentIntelligenceProfile Intelligence { get; set; }

        public WhatsAppContextSnapshot()
        {
            ContactName = "";
            DraftText = "";
            QuotedReplyContext = "";
            EarlierHistoryContext = "";
            UnansweredIncomingBurst = "";
            ThreadContext = "";
            LatestIncomingSummary = "";
            AppName = "WhatsApp Desktop";
            Intelligence = new ContentIntelligenceProfile();
        }

        public string GetSignature()
        {
            return string.Format("{0}|{1}|{2}|{3}",
                WindowHandle,
                ContactName ?? "",
                LatestIncomingSummary ?? "",
                (DraftText ?? "").Length);
        }
    }

    internal static class ContentIntelligenceAnalyzer
    {
        public static ContentIntelligenceProfile Analyze(WhatsAppContextSnapshot snap)
        {
            var profile = new ContentIntelligenceProfile();
            try
            {
                if (snap == null) return profile;

                string incoming = (snap.UnansweredIncomingBurst ?? "").Trim();
                if (string.IsNullOrEmpty(incoming))
                    incoming = (snap.LatestIncomingSummary ?? "").Trim();
                string draft = (snap.DraftText ?? "").Trim();
                string combined = (incoming + " " + draft).Trim();

                // 1. Recommended primary action based on live state
                profile.RecommendedAction = !string.IsNullOrEmpty(draft) ? "improve" : "write-reply";

                if (string.IsNullOrEmpty(combined))
                {
                    return profile;
                }

                // 2. Language & Script Detection (Unicode script ranges + Hinglish/Romanized lexicon)
                profile.DetectedLanguage = DetectLanguageAndDialect(combined);

                // 3. Register / Relationship Tone Detection
                profile.DetectedRegister = DetectRegister(combined, snap.IsGroupChat);

                // 4. Intent & Action Item Extraction
                profile.DetectedIntent = DetectIntentCategory(incoming, draft);
                profile.ExtractedQuestionsAndPoints = ExtractActionablePoints(incoming, snap.QuotedReplyContext);

                return profile;
            }
            catch
            {
                return profile;
            }
        }

        private static string DetectLanguageAndDialect(string text)
        {
            if (Regex.IsMatch(text, @"[\u0600-\u06FF]")) return "Arabic";
            if (Regex.IsMatch(text, @"[\u0900-\u097F]")) return "Hindi (Devanagari)";
            if (Regex.IsMatch(text, @"[\u0D00-\u0D7F]")) return "Malayalam";
            if (Regex.IsMatch(text, @"[\u0B80-\u0BFF]")) return "Tamil";
            if (Regex.IsMatch(text, @"[\u3040-\u30FF]")) return "Japanese";
            if (Regex.IsMatch(text, @"[\u4E00-\u9FFF]")) return "Chinese";

            // Check Romanized Hinglish / Indian conversational markers
            if (Regex.IsMatch(text, @"\b(bhai|yaar|kya|kaise|karo|karna|nahi|haan|acha|theek|kal|aaj|abhi|batao|bhejo|zaroor|shukriya|mashallah|inshallah|alhamdulillah)\b", RegexOptions.IgnoreCase))
            {
                return "Conversational Hinglish / Multilingual";
            }

            if (Regex.IsMatch(text, @"\b(hola|gracias|por favor|buenos|como estas|necesito|mañana)\b", RegexOptions.IgnoreCase))
                return "Spanish";

            if (Regex.IsMatch(text, @"\b(bonjour|merci|s'il vous|avec|pour|demain)\b", RegexOptions.IgnoreCase))
                return "French";

            return "English";
        }

        private static string DetectRegister(string text, bool isGroup)
        {
            bool hasFormalMarkers = Regex.IsMatch(text, @"\b(dear|regards|sincerely|attached|invoice|proposal|quotation|schedule|meeting|deadline|project|approval|client|sir|madam|kindly|please find)\b", RegexOptions.IgnoreCase);
            bool hasEmoji = Regex.IsMatch(text, @"\uD83D[\uDC00-\uDE4F]|\uD83C[\uDF00-\uDFFF]|[\u2600-\u27BF]");
            bool hasCasualMarkers = hasEmoji || Regex.IsMatch(text, @"\b(hey|bro|buddy|yaar|lol|haha|cool|awesome|yep|nope|thx|tbh|btw|omg)\b", RegexOptions.IgnoreCase);

            if (hasFormalMarkers && !hasCasualMarkers)
                return isGroup ? "Professional Team / Group" : "Professional / Business";
            if (hasCasualMarkers && !hasFormalMarkers)
                return "Casual / Friendly";
            if (hasFormalMarkers && hasCasualMarkers)
                return "Warm Professional";
            return isGroup ? "Group Conversation" : "Natural Conversational";
        }

        private static string DetectIntentCategory(string incoming, string draft)
        {
            string target = !string.IsNullOrEmpty(incoming) ? incoming : draft;
            if (string.IsNullOrEmpty(target)) return "New Message";

            if (Regex.IsMatch(target, @"\b(when|what time|schedule|call|meet|meeting|tomorrow|today|available|free|zoom|teams|slot|calendar)\b", RegexOptions.IgnoreCase))
                return "Scheduling / Timing";
            if (Regex.IsMatch(target, @"\b(send|share|file|link|document|pdf|report|sheet|folder|drive|attachment|photo|image|invoice)\b", RegexOptions.IgnoreCase))
                return "Document / Deliverable Request";
            if (Regex.IsMatch(target, @"\b(urgent|asap|immediately|blocked|issue|error|bug|broken|help|problem|fix)\b", RegexOptions.IgnoreCase))
                return "Urgent / Issue Resolution";
            if (Regex.IsMatch(target, @"\b(price|cost|quote|payment|paid|transfer|bank|amount|budget|bill)\b", RegexOptions.IgnoreCase))
                return "Financial / Quote Inquiry";
            if (Regex.IsMatch(target, @"\b(thank|thanks|appreciate|grateful|great job|well done|congrats)\b", RegexOptions.IgnoreCase))
                return "Gratitude / Acknowledgment";
            if (target.Contains("?"))
                return "Direct Question";

            return "Active Conversation";
        }

        private static List<string> ExtractActionablePoints(string incomingBurst, string quoted)
        {
            var points = new List<string>();
            if (!string.IsNullOrWhiteSpace(quoted))
            {
                points.Add("Quoted message being replied to: \"" + quoted.Trim() + "\"");
            }
            if (string.IsNullOrWhiteSpace(incomingBurst)) return points;

            string[] lines = incomingBurst.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = Regex.Replace(rawLine, @"^Incoming:\s*", "").Trim();
                if (line.Length < 3) continue;

                if (line.Contains("?") ||
                    Regex.IsMatch(line, @"\b(please|can you|could you|let me know|send|share|confirm|update|check|need|when|where|how|what|why)\b", RegexOptions.IgnoreCase))
                {
                    if (!points.Contains(line)) points.Add(line);
                }
            }

            // If no explicit question marker matched, take the last 2 incoming lines as core points
            if (points.Count == 0 && lines.Length > 0)
            {
                foreach (string rawLine in lines.Skip(Math.Max(0, lines.Length - 2)))
                {
                    string clean = Regex.Replace(rawLine, @"^Incoming:\s*", "").Trim();
                    if (clean.Length >= 2) points.Add(clean);
                }
            }

            return points.Take(5).ToList();
        }
    }

    internal static class SettingsManager
    {
        public static string SettingsDir
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZenWriteDesktop");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(SettingsDir, "settings.json"); }
        }

        public static string LoadApiKey()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var serializer = new JavaScriptSerializer();
                    var data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(SettingsFile));
                    if (data != null && data.ContainsKey("apiKey") && data["apiKey"] != null)
                    {
                        string saved = data["apiKey"].ToString().Trim();
                        if (!string.IsNullOrEmpty(saved)) return saved;
                    }
                }
            }
            catch { }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidateDirs = new[]
            {
                baseDir,
                Path.GetFullPath(Path.Combine(baseDir, "..")),
                @"C:\Users\CSC\OneDrive\Desktop\Antigravity_Projects\ZenWrite"
            };

            foreach (string dir in candidateDirs)
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    string keyFile = Path.Combine(dir, "ZenWrite Gemini API Key.txt");
                    if (File.Exists(keyFile))
                    {
                        string raw = File.ReadAllText(keyFile).Trim();
                        if (raw.Length > 15) return raw;
                    }
                }
                catch { }
            }

            return "";
        }

        public static void SaveApiKey(string apiKey)
        {
            try
            {
                var serializer = new JavaScriptSerializer();
                var dict = new Dictionary<string, object>
                {
                    { "apiKey", (apiKey ?? "").Trim() }
                };
                File.WriteAllText(SettingsFile, serializer.Serialize(dict), Encoding.UTF8);
            }
            catch { }
        }

        public static List<string> ParseApiKeys(string rawKeyString)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(rawKeyString)) return list;
            foreach (string part in rawKeyString.Split(new[] { ',', ';', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string clean = part.Trim().Trim('"', '\'');
                if (clean.Length > 15 && !list.Contains(clean)) list.Add(clean);
            }
            return list;
        }
    }

    internal static class GeminiClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(28) };
        private static readonly string[] Models = new[]
        {
            "gemini-3.5-flash-lite",
            "gemini-3.8-flash",
            "gemini-3.6-flash",
            "gemini-3.5-flash",
            "gemini-3.1-flash-lite",
            "gemini-3.7-flash",
            "gemini-4-argon",
            "gemini-2.5-flash",
            "gemini-2.5-flash-lite"
        };

        static GeminiClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public static string BuildAdvancedPrompt(
            string action,
            WhatsAppContextSnapshot snap,
            string draftOrNoteText,
            string customInstruction,
            string targetLanguage)
        {
            var intel = (snap != null && snap.Intelligence != null)
                ? snap.Intelligence
                : new ContentIntelligenceProfile();

            string formattingRules = string.Join("\n", new[]
            {
                "Target platform: WhatsApp Desktop messaging.",
                "Channel & Style Adaptation Rules:",
                "- Keep the response natural, human, concise, and directly ready to send on WhatsApp.",
                "- Match the detected register (" + intel.DetectedRegister + ") and language/dialect (" + intel.DetectedLanguage + ") unless translation or a specific tone change was explicitly requested.",
                "- Use WhatsApp formatting ONLY when emphasis or lists genuinely improve readability: *bold* (single asterisks), _italic_ (underscores), ~strikethrough~, or simple '- ' bullet lines.",
                "- STRICTLY FORBIDDEN: Never output Markdown headings (#, ##), double asterisks (**bold**), Markdown links ([text](url)), horizontal rules (---), or placeholder brackets like [Your Name] or [Time] unless unavoidable.",
                "- Return ONLY the final ready-to-send WhatsApp message text. No preamble, no surrounding quotes, no explanations."
            });

            string safeDraft = (draftOrNoteText ?? "").Trim();
            string safeSteer = (customInstruction ?? "").Trim();
            string contact = (snap != null && !string.IsNullOrEmpty(snap.ContactName)) ? snap.ContactName : "Contact";
            string quoted = (snap != null) ? (snap.QuotedReplyContext ?? "").Trim() : "";
            string earlier = (snap != null) ? (snap.EarlierHistoryContext ?? "").Trim() : "";
            string unanswered = (snap != null) ? (snap.UnansweredIncomingBurst ?? "").Trim() : "";
            string fullThread = (snap != null) ? (snap.ThreadContext ?? "").Trim() : "";

            var contextBlock = new StringBuilder();
            contextBlock.AppendLine("Active WhatsApp Chat: " + contact + (snap != null && snap.IsGroupChat ? " (Group Chat)" : " (Direct Chat)"));
            contextBlock.AppendLine("Detected Conversation Intent: " + intel.DetectedIntent);
            contextBlock.AppendLine("Detected Tone/Register: " + intel.DetectedRegister);
            contextBlock.AppendLine("Detected Language: " + intel.DetectedLanguage);

            if (!string.IsNullOrEmpty(quoted))
            {
                contextBlock.AppendLine("\n[SPECIFIC QUOTED MESSAGE BEING REPLIED TO]:\n\"\"\"\n" + quoted + "\n\"\"\"");
            }
            if (!string.IsNullOrEmpty(earlier))
            {
                contextBlock.AppendLine("\n[EARLIER CONVERSATION HISTORY (Background Context)]:\n\"\"\"\n" + earlier + "\n\"\"\"");
            }
            if (!string.IsNullOrEmpty(unanswered))
            {
                contextBlock.AppendLine("\n[LATEST UNANSWERED INCOMING MESSAGE(S) — PRIMARY FOCUS]:\n\"\"\"\n" + unanswered + "\n\"\"\"");
            }
            else if (!string.IsNullOrEmpty(fullThread))
            {
                contextBlock.AppendLine("\n[RECENT CHAT MESSAGES]:\n\"\"\"\n" + fullThread + "\n\"\"\"");
            }

            if (intel.ExtractedQuestionsAndPoints != null && intel.ExtractedQuestionsAndPoints.Count > 0)
            {
                contextBlock.AppendLine("\n[KEY ACTIONABLE POINTS / QUESTIONS TO ADDRESS]:");
                foreach (string pt in intel.ExtractedQuestionsAndPoints)
                {
                    contextBlock.AppendLine("- " + pt);
                }
            }

            if (action == "write-reply")
            {
                var parts = new List<string>
                {
                    "You are ZenWrite AI, an advanced context-aware writing engine integrated inside WhatsApp Desktop.",
                    contextBlock.ToString().Trim()
                };

                if (!string.IsNullOrEmpty(safeDraft))
                {
                    parts.Add("[USER'S ROUGH DRAFT OR REPLY INSTRUCTIONS]:\n\"\"\"\n" + safeDraft + "\n\"\"\"");
                }
                if (!string.IsNullOrEmpty(safeSteer) && safeSteer != safeDraft)
                {
                    parts.Add("[SPECIFIC REPLY INTENT / DIRECTION]:\n\"" + safeSteer + "\"");
                }

                bool hasChatContext = !string.IsNullOrEmpty(unanswered) || !string.IsNullOrEmpty(fullThread) || !string.IsNullOrEmpty(quoted);

                if (hasChatContext && (!string.IsNullOrEmpty(safeDraft) || !string.IsNullOrEmpty(safeSteer)))
                {
                    parts.Add("Task: Write a natural, context-aware WhatsApp reply that directly answers the [LATEST UNANSWERED INCOMING MESSAGE(S)] and every point in [KEY ACTIONABLE POINTS / QUESTIONS TO ADDRESS], while seamlessly following the user's rough draft / reply direction above. Never output generic filler greetings.");
                }
                else if (hasChatContext)
                {
                    parts.Add("Task: Write a natural, context-aware WhatsApp reply that directly addresses EVERY specific question, request, or topic in the [LATEST UNANSWERED INCOMING MESSAGE(S)] and [KEY ACTIONABLE POINTS / QUESTIONS TO ADDRESS]. Acknowledge concrete details naturally without inventing fake facts. NEVER reply with generic filler like 'How can I help you today?'.");
                }
                else if (!string.IsNullOrEmpty(safeDraft) || !string.IsNullOrEmpty(safeSteer))
                {
                    string idea = !string.IsNullOrEmpty(safeSteer) ? safeSteer : safeDraft;
                    parts.Add("Task: Write a natural, ready-to-send WhatsApp message based on this note/draft: \"" + idea + "\".");
                }
                else
                {
                    parts.Add("Task: Write a friendly, natural WhatsApp check-in reply ready to send to " + contact + ".");
                }

                parts.Add(formattingRules);
                return string.Join("\n\n", parts);
            }

            string taskLine;
            switch (action)
            {
                case "improve":
                    taskLine = "Task: Improve and polish the user's message so it reads naturally, clearly, and effectively for this specific WhatsApp conversation while preserving the exact intent, details, and personal voice.";
                    break;
                case "grammar":
                    taskLine = "Task: Fix all spelling, grammar, punctuation, and awkward phrasing in the user's message while strictly preserving the exact meaning, language, and conversational tone.";
                    break;
                case "rephrase":
                    taskLine = "Task: Rephrase the user's message with fresh, natural, well-crafted wording that fits the active WhatsApp conversation while keeping the exact same meaning.";
                    break;
                case "shorter":
                    taskLine = "Task: Make the user's message crisp, shorter, and more direct while preserving every essential fact.";
                    break;
                case "longer":
                    taskLine = "Task: Expand the user's message slightly with helpful clarity, natural warmth, and context relevant to the active conversation without fluff.";
                    break;
                case "friendlier":
                    taskLine = "Task: Rewrite the user's message to sound warmer, friendlier, and more approachable while keeping the original intent intact.";
                    break;
                case "formal":
                    taskLine = "Task: Rewrite the user's message to sound more polished, respectful, and professional while keeping the original meaning intact.";
                    break;
                case "translate":
                    taskLine = "Task: Translate the user's message naturally into " + (string.IsNullOrEmpty(targetLanguage) ? "English" : targetLanguage) + ", preserving conversational tone, intent, and WhatsApp formatting.";
                    break;
                case "custom":
                    taskLine = !string.IsNullOrEmpty(safeDraft)
                        ? "Task: Modify or rewrite the user's message following this exact instruction: \"" + safeSteer + "\"."
                        : "Task: Draft a ready-to-send WhatsApp message for this conversation following this exact instruction: \"" + safeSteer + "\".";
                    break;
                default:
                    taskLine = "Task: Polish and improve the user's message while preserving its intent.";
                    break;
            }

            var bodyParts = new List<string>
            {
                "You are ZenWrite AI, an advanced context-aware writing engine inside WhatsApp Desktop.",
                contextBlock.ToString().Trim(),
                taskLine
            };

            if (!string.IsNullOrEmpty(safeDraft))
            {
                bodyParts.Add("[USER'S MESSAGE TO TRANSFORM]:\n\"\"\"\n" + safeDraft + "\n\"\"\"");
            }
            if (!string.IsNullOrEmpty(safeSteer) && action != "custom")
            {
                bodyParts.Add("[ADDITIONAL GUIDANCE]: \"" + safeSteer + "\"");
            }

            bodyParts.Add(formattingRules);
            return string.Join("\n\n", bodyParts);
        }

        public static async Task<string> GenerateAsync(string prompt, double temperature = 0.35)
        {
            string rawKeys = SettingsManager.LoadApiKey();
            List<string> apiKeys = SettingsManager.ParseApiKeys(rawKeys);
            if (apiKeys.Count == 0)
            {
                throw new InvalidOperationException("No Gemini API Key configured. Click '🔑 Key' in the top-right corner to paste your Gemini API key.");
            }

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string lastError = "Unknown Gemini API error.";

            foreach (string key in apiKeys)
            {
                foreach (string model in Models)
                {
                    try
                    {
                        string url = string.Format("https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent?key={1}", model, Uri.EscapeDataString(key));
                        var payload = new Dictionary<string, object>
                        {
                            {
                                "contents", new object[]
                                {
                                    new Dictionary<string, object>
                                    {
                                        {
                                            "parts", new object[]
                                            {
                                                new Dictionary<string, object> { { "text", prompt } }
                                            }
                                        }
                                    }
                                }
                            },
                            {
                                "generationConfig", new Dictionary<string, object>
                                {
                                    { "temperature", temperature },
                                    { "maxOutputTokens", 1024 }
                                }
                            }
                        };

                        string jsonPayload = serializer.Serialize(payload);
                        using (var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"))
                        using (HttpResponseMessage resp = await Http.PostAsync(url, content))
                        {
                            string respText = await resp.Content.ReadAsStringAsync();
                            if (!resp.IsSuccessStatusCode)
                            {
                                lastError = string.Format("HTTP {0} ({1})", (int)resp.StatusCode, model);
                                continue;
                            }

                            var root = serializer.Deserialize<Dictionary<string, object>>(respText);
                            if (root != null && root.ContainsKey("candidates"))
                            {
                                var candidates = root["candidates"] as System.Collections.ArrayList;
                                if (candidates != null && candidates.Count > 0)
                                {
                                    var cand = candidates[0] as Dictionary<string, object>;
                                    if (cand != null && cand.ContainsKey("content"))
                                    {
                                        var cObj = cand["content"] as Dictionary<string, object>;
                                        if (cObj != null && cObj.ContainsKey("parts"))
                                        {
                                            var partsList = cObj["parts"] as System.Collections.ArrayList;
                                            if (partsList != null && partsList.Count > 0)
                                            {
                                                var sb = new StringBuilder();
                                                foreach (var pItem in partsList)
                                                {
                                                    var pDict = pItem as Dictionary<string, object>;
                                                    if (pDict != null && pDict.ContainsKey("text") && pDict["text"] != null)
                                                    {
                                                        sb.Append(pDict["text"].ToString());
                                                    }
                                                }
                                                string result = CleanOutput(sb.ToString());
                                                if (!string.IsNullOrEmpty(result)) return result;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        lastError = ex.Message;
                    }
                }
            }

            throw new Exception("Gemini AI request failed: " + lastError);
        }

        private static string CleanOutput(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            if (s.StartsWith("```") && s.EndsWith("```"))
            {
                int firstNl = s.IndexOf('\n');
                if (firstNl > 0)
                {
                    s = s.Substring(firstNl + 1, s.Length - firstNl - 4).Trim();
                }
            }
            s = Regex.Replace(s, @"\*\*([^\*\n]+)\*\*", "*$1*");
            return s.Trim();
        }
    }

    internal static class WhatsAppInspector
    {
        public static IntPtr FindVisibleWhatsAppWindow()
        {
            IntPtr foundHwnd = IntPtr.Zero;
            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                string title, procName;
                if (IsWhatsAppWindow(hWnd, out title, out procName))
                {
                    foundHwnd = hWnd;
                    return false; // stop enumeration
                }
                return true;
            }, IntPtr.Zero);
            return foundHwnd;
        }

        public static bool IsWhatsAppWindow(IntPtr hWnd, out string title, out string procName)
        {
            title = "";
            procName = "";
            if (hWnd == IntPtr.Zero || !NativeMethods.IsWindowVisible(hWnd) || NativeMethods.IsIconic(hWnd))
                return false;

            NativeMethods.RECT r;
            if (!NativeMethods.GetWindowRect(hWnd, out r))
                return false;

            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            // Must be a real, visible main application window on screen (never a 0x0 helper HWND)
            if (w < 350 || h < 300 || r.Right < 150 || r.Bottom < 150)
                return false;

            title = NativeMethods.GetWindowTitle(hWnd);
            if (string.IsNullOrWhiteSpace(title))
                return false;

            // Never match our own ZenWrite window
            if (title.IndexOf("ZenWrite", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
            if (pid != 0)
            {
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                    {
                        procName = p.ProcessName ?? "";
                    }
                }
                catch { }
            }

            if (procName.IndexOf("ZenWrite", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            // Match actual WhatsApp Desktop app window or WhatsApp Web browser window
            if (procName.IndexOf("WhatsApp", StringComparison.OrdinalIgnoreCase) >= 0 &&
                title.IndexOf("WhatsApp", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (title.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase) ||
                title.IndexOf("WhatsApp Web", StringComparison.OrdinalIgnoreCase) >= 0 ||
                Regex.IsMatch(title, @"^\(\d+\)\s*WhatsApp", RegexOptions.IgnoreCase))
                return true;

            return false;
        }

        public static WhatsAppContextSnapshot CaptureSnapshot(IntPtr preferredHwnd)
        {
            // Prefer a visible WhatsApp Desktop window if available!
            IntPtr waHwnd = FindVisibleWhatsAppWindow();
            IntPtr targetHwnd = waHwnd != IntPtr.Zero ? waHwnd : preferredHwnd;

            var snap = new WhatsAppContextSnapshot
            {
                WindowHandle = targetHwnd
            };

            if (targetHwnd == IntPtr.Zero) return snap;

            NativeMethods.RECT winRect;
            if (!NativeMethods.GetWindowRect(targetHwnd, out winRect)) return snap;
            snap.WindowRect = winRect;

            int winWidth = Math.Max(400, winRect.Right - winRect.Left);
            int winHeight = Math.Max(300, winRect.Bottom - winRect.Top);

            int defaultComposeLeft = winRect.Left + (int)(winWidth * 0.34);
            int defaultComposeTop = winRect.Bottom - 62;
            int defaultComposeWidth = Math.Max(200, winWidth - (int)(winWidth * 0.34) - 65);
            snap.ComposeBoxRect = new Rectangle(defaultComposeLeft, defaultComposeTop, defaultComposeWidth, 44);

            string title, procName;
            snap.IsWhatsApp = IsWhatsAppWindow(targetHwnd, out title, out procName);
            snap.AppName = snap.IsWhatsApp ? "WhatsApp Desktop" : (!string.IsNullOrEmpty(title) ? title : "Desktop App");

            try
            {
                var uiaTask = Task.Run(() => InspectViaUIA(targetHwnd, winRect, snap));
                uiaTask.Wait(1300);
            }
            catch { }

            snap.Intelligence = ContentIntelligenceAnalyzer.Analyze(snap);
            return snap;
        }

        private static void InspectViaUIA(IntPtr targetHwnd, NativeMethods.RECT winRect, WhatsAppContextSnapshot snap)
        {
            try
            {
                AutomationElement root = AutomationElement.FromHandle(targetHwnd);
                if (root == null) return;

                int winWidth = winRect.Right - winRect.Left;
                int winHeight = winRect.Bottom - winRect.Top;
                double chatPaneMinX = winRect.Left + (winWidth * 0.27);
                double composeAreaMinY = winRect.Bottom - 150;
                double quotedAreaMinY = winRect.Bottom - 225;
                double headerAreaMaxY = winRect.Top + 120;

                AutomationElementCollection allElements = root.FindAll(
                    TreeScope.Descendants,
                    new OrCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group)
                    ));

                if (allElements == null) return;

                var rawMessages = new List<Tuple<double, bool, string>>();
                var quotedCandidates = new List<string>();
                int count = Math.Min(allElements.Count, 550);

                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        AutomationElement el = allElements[i];
                        var r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width < 10 || r.Height < 8) continue;
                        if (r.Left < chatPaneMinX) continue; // Ignore left chat list sidebar

                        var ct = el.Current.ControlType;
                        string name = (el.Current.Name ?? "").Trim();

                        // 1. Compose box detection at bottom-right
                        if ((ct == ControlType.Edit || ct == ControlType.Document) && r.Top >= composeAreaMinY)
                        {
                            snap.ComposeBoxRect = new Rectangle((int)r.Left, (int)r.Top, (int)r.Width, (int)r.Height);

                            string valText = "";
                            object valPatternObj;
                            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out valPatternObj))
                            {
                                valText = ((ValuePattern)valPatternObj).Current.Value ?? "";
                            }
                            if (string.IsNullOrWhiteSpace(valText))
                            {
                                object txtPatternObj;
                                if (el.TryGetCurrentPattern(TextPattern.Pattern, out txtPatternObj))
                                {
                                    valText = ((TextPattern)txtPatternObj).DocumentRange.GetText(2500) ?? "";
                                }
                            }
                            valText = valText.Trim();
                            if (!string.IsNullOrEmpty(valText) &&
                                !valText.StartsWith("Type a message", StringComparison.OrdinalIgnoreCase))
                            {
                                snap.DraftText = valText;
                            }
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(name) || name.Length < 2) continue;
                        if (IsNoiseLabel(name)) continue;

                        // 2. Contact / Group Header at top of right chat pane
                        if (r.Top <= headerAreaMaxY && r.Top >= winRect.Top + 18)
                        {
                            if (string.IsNullOrEmpty(snap.ContactName) && name.Length <= 70 && !name.Contains("\n"))
                            {
                                snap.ContactName = name;
                            }
                            else if (name.Contains(",") && name.Length > 10)
                            {
                                snap.IsGroupChat = true;
                            }
                            continue;
                        }

                        // 3. Quoted reply preview bar directly above compose box
                        if (r.Top >= quotedAreaMinY && r.Bottom <= snap.ComposeBoxRect.Top + 8)
                        {
                            string cleanedQuote = Regex.Replace(name, @"\s+", " ").Trim();
                            if (cleanedQuote.Length >= 3 && cleanedQuote.Length <= 400 && !quotedCandidates.Contains(cleanedQuote))
                            {
                                quotedCandidates.Add(cleanedQuote);
                            }
                        }

                        // 4. Chat message bubbles in conversation area
                        if (r.Top > headerAreaMaxY && r.Bottom < composeAreaMinY + 8)
                        {
                            string cleaned = Regex.Replace(name, @"\s+", " ").Trim();
                            // Strip trailing timestamp like "10:42 PM"
                            cleaned = Regex.Replace(cleaned, @"\s+\d{1,2}:\d{2}\s*(AM|PM|am|pm)?\s*$", "").Trim();
                            if (cleaned.Length >= 2 && cleaned.Length <= 1000)
                            {
                                double centerX = r.Left + (r.Width / 2.0);
                                bool isOutgoing = centerX > (winRect.Left + winWidth * 0.63);
                                rawMessages.Add(Tuple.Create(r.Top, isOutgoing, cleaned));
                            }
                        }
                    }
                    catch { }
                }

                if (quotedCandidates.Count > 0)
                {
                    snap.QuotedReplyContext = string.Join(" — ", quotedCandidates.Take(2));
                }

                if (rawMessages.Count > 0)
                {
                    var ordered = rawMessages
                        .OrderBy(m => m.Item1)
                        .ToList();

                    // Deduplicate consecutive identical strings
                    var deduped = new List<Tuple<bool, string>>();
                    foreach (var item in ordered)
                    {
                        if (deduped.Count == 0 || !string.Equals(deduped[deduped.Count - 1].Item2, item.Item3, StringComparison.Ordinal))
                        {
                            deduped.Add(Tuple.Create(item.Item2, item.Item3));
                        }
                    }

                    if (deduped.Count > 18)
                        deduped = deduped.Skip(deduped.Count - 18).ToList();

                    // Find index of the user's last sent message ("You:")
                    int lastOutgoingIdx = -1;
                    for (int i = deduped.Count - 1; i >= 0; i--)
                    {
                        if (deduped[i].Item1)
                        {
                            lastOutgoingIdx = i;
                            break;
                        }
                    }

                    var allLines = new List<string>();
                    var earlierLines = new List<string>();
                    var unansweredLines = new List<string>();

                    for (int i = 0; i < deduped.Count; i++)
                    {
                        string prefix = deduped[i].Item1 ? "You: " : "Incoming: ";
                        string formatted = prefix + deduped[i].Item2;
                        allLines.Add(formatted);

                        if (lastOutgoingIdx >= 0 && i <= lastOutgoingIdx)
                        {
                            earlierLines.Add(formatted);
                        }
                        else if (!deduped[i].Item1)
                        {
                            unansweredLines.Add(formatted);
                        }
                    }

                    // If the last message in the chat was sent by "You:", take the last 2 incoming messages as reference
                    if (unansweredLines.Count == 0)
                    {
                        for (int i = deduped.Count - 1; i >= 0 && unansweredLines.Count < 2; i--)
                        {
                            if (!deduped[i].Item1)
                                unansweredLines.Insert(0, "Incoming: " + deduped[i].Item2);
                        }
                    }

                    snap.ThreadContext = string.Join("\n", allLines);
                    snap.EarlierHistoryContext = string.Join("\n", earlierLines);
                    snap.UnansweredIncomingBurst = string.Join("\n", unansweredLines);

                    if (unansweredLines.Count > 0)
                    {
                        string latestRaw = unansweredLines[unansweredLines.Count - 1].Substring("Incoming: ".Length);
                        snap.LatestIncomingSummary = latestRaw.Length > 95 ? latestRaw.Substring(0, 92) + "..." : latestRaw;
                    }
                }
            }
            catch { }
        }

        private static bool IsNoiseLabel(string s)
        {
            string lower = s.ToLowerInvariant();
            string[] exactNoise = new[]
            {
                "whatsapp", "type a message", "search or start new chat", "attach",
                "emoji", "gif", "sticker", "voice message", "send", "menu", "more options",
                "video call", "voice call", "search", "chats", "calls", "status", "archived",
                "starred messages", "settings", "profile", "unread", "favorites", "groups"
            };
            if (exactNoise.Contains(lower)) return true;
            if (Regex.IsMatch(lower, @"^\d{1,2}:\d{2}\s*(am|pm)?$")) return true;
            return false;
        }

        public static string GrabDraftViaClipboard(IntPtr targetHwnd, Rectangle composeRect)
        {
            if (targetHwnd == IntPtr.Zero) return "";
            IDataObject previousClipboard = null;
            string previousText = null;
            try
            {
                if (Clipboard.ContainsText()) previousText = Clipboard.GetText();
                else previousClipboard = Clipboard.GetDataObject();
            }
            catch { }

            string captured = "";
            try
            {
                Clipboard.Clear();
                FocusComposeBox(targetHwnd, composeRect);
                Thread.Sleep(85);
                SendKeys.SendWait("^a");
                Thread.Sleep(50);
                SendKeys.SendWait("^c");
                Thread.Sleep(110);
                SendKeys.SendWait("{RIGHT}");

                if (Clipboard.ContainsText())
                {
                    captured = (Clipboard.GetText() ?? "").Trim();
                }
            }
            catch { }
            finally
            {
                try
                {
                    if (previousText != null) Clipboard.SetText(previousText);
                    else if (previousClipboard != null) Clipboard.SetDataObject(previousClipboard);
                }
                catch { }
            }

            return captured;
        }

        public static void FocusComposeBox(IntPtr targetHwnd, Rectangle composeRect)
        {
            if (targetHwnd == IntPtr.Zero) return;
            if (NativeMethods.IsIconic(targetHwnd))
            {
                NativeMethods.ShowWindow(targetHwnd, NativeMethods.SW_RESTORE);
                Thread.Sleep(80);
            }
            NativeMethods.SetForegroundWindow(targetHwnd);
            Thread.Sleep(65);

            if (composeRect.Width > 20 && composeRect.Height > 10)
            {
                int clickX = composeRect.Left + Math.Min(120, composeRect.Width / 2);
                int clickY = composeRect.Top + (composeRect.Height / 2);
                Cursor.Position = new Point(clickX, clickY);
                Thread.Sleep(25);
                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTDOWN | NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(45);
            }
        }

        public static void InsertTextIntoComposeBox(IntPtr targetHwnd, Rectangle composeRect, string newText, bool replaceExisting = true)
        {
            if (string.IsNullOrEmpty(newText)) return;

            IntPtr waHwnd = FindVisibleWhatsAppWindow();
            if (waHwnd != IntPtr.Zero && targetHwnd != waHwnd)
            {
                targetHwnd = waHwnd;
            }

            if (targetHwnd == IntPtr.Zero)
            {
                Clipboard.SetText(newText);
                return;
            }

            try
            {
                Clipboard.SetText(newText);
                FocusComposeBox(targetHwnd, composeRect);
                Thread.Sleep(70);

                if (replaceExisting)
                {
                    SendKeys.SendWait("^a");
                    Thread.Sleep(45);
                }

                SendKeys.SendWait("^v");
                Thread.Sleep(110);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Text was copied to your clipboard. Press Ctrl+V inside WhatsApp to paste.\n\nDetails: " + ex.Message,
                    "ZenWrite AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    internal class FloatingWandForm : Form
    {
        private readonly Action _onWandClicked;
        private bool _isHovered;
        private bool _isDragging;
        private Point _dragStartPoint;
        private Point _manualOffset = Point.Empty;

        private static readonly Color BgDark = Color.FromArgb(26, 31, 36);
        private static readonly Color BorderGold = Color.FromArgb(212, 175, 55);
        private static readonly Color GoldBright = Color.FromArgb(245, 208, 97);

        public FloatingWandForm(Action onWandClicked)
        {
            _onWandClicked = onWandClicked;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(42, 42);
            DoubleBuffered = true;
            BackColor = Color.Magenta;
            TransparencyKey = Color.Magenta;
            Cursor = Cursors.Hand;

            var tip = new ToolTip();
            tip.SetToolTip(this, "ZenWrite AI Magic Wand (Alt+W)\nContext-Aware Reply, Polish, Grammar & Tone\nDrag to reposition");
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_NOACTIVATE = 0x08000000;
                const int WS_EX_TOOLWINDOW = 0x00000080;
                const int WS_EX_TOPMOST = 0x00000008;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                return cp;
            }
        }

        public Point ManualOffset
        {
            get { return _manualOffset; }
        }

        public void ResetOffset()
        {
            _manualOffset = Point.Empty;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                _dragStartPoint = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left)
            {
                int dx = e.X - _dragStartPoint.X;
                int dy = e.Y - _dragStartPoint.Y;
                if (!_isDragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
                {
                    _isDragging = true;
                }
                if (_isDragging)
                {
                    Location = new Point(Left + dx, Top + dy);
                    _manualOffset = new Point(_manualOffset.X + dx, _manualOffset.Y + dy);
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && !_isDragging)
            {
                if (_onWandClicked != null) _onWandClicked();
            }
            _isDragging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(2, 2, Width - 5, Height - 5);
            using (var bgBrush = new SolidBrush(_isHovered ? Color.FromArgb(38, 44, 52) : BgDark))
            using (var borderPen = new Pen(_isHovered ? GoldBright : BorderGold, _isHovered ? 2.2f : 1.6f))
            {
                g.FillEllipse(bgBrush, rect);
                g.DrawEllipse(borderPen, rect);
            }

            Color iconColor = _isHovered ? GoldBright : BorderGold;
            using (var wandPen = new Pen(iconColor, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var sparkleBrush = new SolidBrush(iconColor))
            {
                g.DrawLine(wandPen, 12, 28, 26, 14);
                DrawFourPointStar(g, sparkleBrush, 27, 11, 4.5f);
                DrawFourPointStar(g, sparkleBrush, 16, 11, 3.0f);
                DrawFourPointStar(g, sparkleBrush, 29, 22, 3.0f);
            }
        }

        private static void DrawFourPointStar(Graphics g, Brush brush, float cx, float cy, float r)
        {
            float inner = r * 0.35f;
            PointF[] pts = new[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + inner, cy - inner),
                new PointF(cx + r, cy),
                new PointF(cx + inner, cy + inner),
                new PointF(cx, cy + r),
                new PointF(cx - inner, cy + inner),
                new PointF(cx - r, cy),
                new PointF(cx - inner, cy - inner)
            };
            g.FillPolygon(brush, pts);
        }
    }

    internal class PopoverForm : Form
    {
        private WhatsAppContextSnapshot _snapshot;
        private string _lastInsertedBackup = "";
        private string _lastContextSignature = "";
        private bool _isGenerating = false;
        private bool _isResizing = false;

        private Panel _headerPanel;
        private Label _contextBadge;
        private Label _incomingPreviewLabel;
        private Label _intelTagsLabel;
        private TextBox _draftOrReplyNoteBox;
        private Label _draftLabel;
        private Button _writeReplyBtn;
        private Button _improveBtn;
        private TextBox _outputBox;
        private TextBox _steerBox;
        private ComboBox _langCombo;
        private Button _insertBtn;
        private Button _undoBtn;
        private Button _copyBtn;
        private Label _statusLabel;

        private static readonly Color SurfaceBg = Color.FromArgb(18, 21, 26);
        private static readonly Color CardBg = Color.FromArgb(28, 33, 40);
        private static readonly Color CardHoverBg = Color.FromArgb(40, 47, 58);
        private static readonly Color ContextCardBg = Color.FromArgb(23, 28, 35);
        private static readonly Color InputBg = Color.FromArgb(13, 16, 20);
        private static readonly Color BorderColor = Color.FromArgb(52, 60, 72);
        private static readonly Color GoldAccent = Color.FromArgb(212, 175, 55);
        private static readonly Color GoldHighlightBg = Color.FromArgb(56, 46, 21);
        private static readonly Color GreenAccent = Color.FromArgb(74, 222, 128);
        private static readonly Color TextPrimary = Color.FromArgb(240, 243, 248);
        private static readonly Color TextMuted = Color.FromArgb(156, 166, 181);

        public bool IsResizing
        {
            get { return _isResizing; }
        }

        public PopoverForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Font = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            Size = new Size(580, 700);
            MinimumSize = new Size(520, 640);
            TopMost = true;
            BackColor = SurfaceBg;
            ForeColor = TextPrimary;
            DoubleBuffered = true;
            KeyPreview = true;

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            ResizeBegin += (s, e) => _isResizing = true;
            ResizeEnd += (s, e) => { _isResizing = false; Invalidate(); };

            BuildUI();
        }

        // Hardware-composited zero-flicker rendering across all child controls during resize & hover
        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_COMPOSITED = 0x02000000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_COMPOSITED;
                return cp;
            }
        }

        // Smooth native Windows borderless resizing from edges & bottom corners (64-bit safe)
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTLEFT = 10;
            const int HTRIGHT = 11;
            const int HTBOTTOM = 15;
            const int HTBOTTOMLEFT = 16;
            const int HTBOTTOMRIGHT = 17;

            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result.ToInt64() == 1L)
            {
                Point pos = PointToClient(Cursor.Position);
                const int grip = 14;
                const int edge = 6;

                if (pos.X >= Width - grip && pos.Y >= Height - grip)
                    m.Result = new IntPtr(HTBOTTOMRIGHT);
                else if (pos.X <= grip && pos.Y >= Height - grip)
                    m.Result = new IntPtr(HTBOTTOMLEFT);
                else if (pos.X >= Width - edge)
                    m.Result = new IntPtr(HTRIGHT);
                else if (pos.X <= edge)
                    m.Result = new IntPtr(HTLEFT);
                else if (pos.Y >= Height - edge)
                    m.Result = new IntPtr(HTBOTTOM);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                string defaultAct = (_snapshot != null && _snapshot.Intelligence != null)
                    ? _snapshot.Intelligence.RecommendedAction
                    : "write-reply";
                var _ = RunActionAsync(defaultAct);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(GoldAccent, 1.5f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            // Draw subtle resize grip dots in bottom-right corner
            using (var brush = new SolidBrush(BorderColor))
            {
                e.Graphics.FillRectangle(brush, Width - 8, Height - 8, 3, 3);
                e.Graphics.FillRectangle(brush, Width - 13, Height - 8, 3, 3);
                e.Graphics.FillRectangle(brush, Width - 8, Height - 13, 3, 3);
            }
        }

        private static TableLayoutPanel CreateFluidGrid(int columns, Point location, Size size, AnchorStyles anchor)
        {
            var grid = new TableLayoutPanel
            {
                ColumnCount = columns,
                RowCount = 1,
                Location = location,
                Size = size,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = anchor
            };
            float pct = 100f / columns;
            for (int i = 0; i < columns; i++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
            }
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            return grid;
        }

        private void BuildUI()
        {
            SuspendLayout();
            int pad = 16;
            int innerW = Width - (pad * 2);

            // 1. Header Bar (Native zero-jitter Win32 dragging via WM_NCLBUTTONDOWN)
            _headerPanel = new Panel
            {
                Location = new Point(2, 2),
                Size = new Size(Width - 4, 44),
                BackColor = Color.FromArgb(25, 29, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            var titleLabel = new Label
            {
                Text = "✨ ZenWrite AI — WhatsApp Context Engine",
                Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold),
                ForeColor = GoldAccent,
                AutoSize = true,
                Location = new Point(14, 12),
                UseMnemonic = false
            };

            var syncBtn = CreateFlatButton("↻ Sync", new Point(Width - 202, 8), new Size(76, 28), CardBg, GoldAccent);
            syncBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            syncBtn.Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
            syncBtn.Click += (s, e) => RefreshContextNow(true);

            var keyBtn = CreateFlatButton("🔑 Key", new Point(Width - 120, 8), new Size(72, 28), CardBg, TextPrimary);
            keyBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            keyBtn.Click += (s, e) => PromptForApiKey();

            var closeBtn = CreateFlatButton("✕", new Point(Width - 42, 8), new Size(32, 28), CardBg, TextMuted);
            closeBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            closeBtn.Click += (s, e) => Hide();

            MouseEventHandler nativeDrag = (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, 0);
                }
            };
            _headerPanel.MouseDown += nativeDrag;
            titleLabel.MouseDown += nativeDrag;

            _headerPanel.Controls.Add(titleLabel);
            _headerPanel.Controls.Add(syncBtn);
            _headerPanel.Controls.Add(keyBtn);
            _headerPanel.Controls.Add(closeBtn);
            Controls.Add(_headerPanel);

            // 2. Live Context Awareness Card (shows detected Contact, Latest Incoming Message & Content Intelligence)
            var contextCard = new Panel
            {
                Location = new Point(pad, 54),
                Size = new Size(innerW, 74),
                BackColor = ContextCardBg,
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _contextBadge = new Label
            {
                Text = "💬 Active Chat: Scanning WhatsApp Desktop...",
                ForeColor = GoldAccent,
                Font = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold),
                Location = new Point(10, 7),
                Size = new Size(innerW - 22, 20),
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _incomingPreviewLabel = new Label
            {
                Text = "Latest message context will appear here automatically when a WhatsApp chat is open.",
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Location = new Point(10, 28),
                Size = new Size(innerW - 22, 20),
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _intelTagsLabel = new Label
            {
                Text = "🧠 Tone: Auto • Language: Auto • Intent: Ready",
                ForeColor = GreenAccent,
                Font = new Font("Segoe UI", 8.0f, FontStyle.Regular),
                Location = new Point(10, 49),
                Size = new Size(innerW - 22, 18),
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            contextCard.Controls.Add(_contextBadge);
            contextCard.Controls.Add(_incomingPreviewLabel);
            contextCard.Controls.Add(_intelTagsLabel);
            Controls.Add(contextCard);

            // 3. 1-Click Smart Quick-Intent Reply Bar (Fluid 6-column TableLayoutPanel)
            int intentTop = 136;
            var intentHeader = new Label
            {
                Text = "⚡ 1-Click Smart Reply Intents (Context-Aware):",
                ForeColor = TextMuted,
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                Location = new Point(pad, intentTop),
                AutoSize = true,
                UseMnemonic = false
            };
            Controls.Add(intentHeader);

            int pillTop = intentTop + 20;
            var intentGrid = CreateFluidGrid(6, new Point(pad, pillTop), new Size(innerW, 30), AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);
            Tuple<string, string>[] quickIntents = new[]
            {
                Tuple.Create("👍 Agree", "Agree warmly, confirm all points, and keep it natural."),
                Tuple.Create("⏳ Later", "Acknowledge politely and let them know I will check and reply shortly."),
                Tuple.Create("❓ Details", "Ask a polite clarifying question about the key details needed."),
                Tuple.Create("🙏 Thanks", "Express genuine thanks and acknowledge their message warmly."),
                Tuple.Create("📅 Meet", "Suggest a quick call or meeting time to discuss further."),
                Tuple.Create("🙅 Decline", "Politely and gracefully decline while keeping goodwill.")
            };

            for (int i = 0; i < quickIntents.Length; i++)
            {
                string label = quickIntents[i].Item1;
                string steer = quickIntents[i].Item2;
                var pill = CreateFluidButton(label, CardBg, TextPrimary, new Padding(i == 0 ? 0 : 3, 0, i == 5 ? 0 : 3, 0));
                pill.Font = new Font("Segoe UI", 8.0f, FontStyle.Regular);
                pill.Click += async (s, e) => await RunActionAsync("write-reply", steer);
                intentGrid.Controls.Add(pill, i, 0);
            }
            Controls.Add(intentGrid);

            // 4. Draft / Reply Instructions Box
            int draftSectionTop = pillTop + 38;
            _draftLabel = new Label
            {
                Text = "Current Draft / Reply Instructions (Ctrl+Enter to Generate):",
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                Location = new Point(pad, draftSectionTop + 4),
                AutoSize = true,
                UseMnemonic = false
            };
            Controls.Add(_draftLabel);

            var grabBtn = CreateFlatButton("↻ Grab Draft", new Point(Width - pad - 122, draftSectionTop), new Size(122, 26), CardBg, GoldAccent);
            grabBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            grabBtn.Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
            grabBtn.Click += (s, e) => GrabDraftManually();
            Controls.Add(grabBtn);

            _draftOrReplyNoteBox = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(pad, draftSectionTop + 30),
                Size = new Size(innerW, 58),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(_draftOrReplyNoteBox);

            // 5. Core AI Action Buttons (Fluid 2-col and 4-col TableLayoutPanels)
            int row1Top = draftSectionTop + 96;
            var row1Grid = CreateFluidGrid(2, new Point(pad, row1Top), new Size(innerW, 36), AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);
            _writeReplyBtn = CreateFluidButton("✨ Write Context Reply", GoldHighlightBg, GoldAccent, new Padding(0, 0, 4, 0));
            _writeReplyBtn.Font = new Font("Segoe UI Semibold", 9.0f, FontStyle.Bold);
            _writeReplyBtn.FlatAppearance.BorderColor = GoldAccent;
            _writeReplyBtn.Click += async (s, e) => await RunActionAsync("write-reply");
            row1Grid.Controls.Add(_writeReplyBtn, 0, 0);

            _improveBtn = CreateFluidButton("✦ Improve Message", CardBg, TextPrimary, new Padding(4, 0, 0, 0));
            _improveBtn.Font = new Font("Segoe UI Semibold", 9.0f, FontStyle.Bold);
            _improveBtn.Click += async (s, e) => await RunActionAsync("improve");
            row1Grid.Controls.Add(_improveBtn, 1, 0);
            Controls.Add(row1Grid);

            int row2Top = row1Top + 42;
            var row2Grid = CreateFluidGrid(2, new Point(pad, row2Top), new Size(innerW, 33), AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);
            var grammarBtn = CreateFluidButton("✓ Fix Spelling & Grammar", CardBg, TextPrimary, new Padding(0, 0, 4, 0));
            grammarBtn.Click += async (s, e) => await RunActionAsync("grammar");
            row2Grid.Controls.Add(grammarBtn, 0, 0);

            var rephraseBtn = CreateFluidButton("↻ Rephrase Smoothly", CardBg, TextPrimary, new Padding(4, 0, 0, 0));
            rephraseBtn.Click += async (s, e) => await RunActionAsync("rephrase");
            row2Grid.Controls.Add(rephraseBtn, 1, 0);
            Controls.Add(row2Grid);

            int row3Top = row2Top + 39;
            var row3Grid = CreateFluidGrid(4, new Point(pad, row3Top), new Size(innerW, 31), AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right);
            var shorterBtn = CreateFluidButton("↓ Shorter", CardBg, TextPrimary, new Padding(0, 0, 3, 0));
            shorterBtn.Click += async (s, e) => await RunActionAsync("shorter");
            row3Grid.Controls.Add(shorterBtn, 0, 0);

            var longerBtn = CreateFluidButton("↑ Longer", CardBg, TextPrimary, new Padding(3, 0, 3, 0));
            longerBtn.Click += async (s, e) => await RunActionAsync("longer");
            row3Grid.Controls.Add(longerBtn, 1, 0);

            var friendlierBtn = CreateFluidButton("☺ Friendly", CardBg, TextPrimary, new Padding(3, 0, 3, 0));
            friendlierBtn.Click += async (s, e) => await RunActionAsync("friendlier");
            row3Grid.Controls.Add(friendlierBtn, 2, 0);

            var formalBtn = CreateFluidButton("👔 Formal", CardBg, TextPrimary, new Padding(3, 0, 0, 0));
            formalBtn.Click += async (s, e) => await RunActionAsync("formal");
            row3Grid.Controls.Add(formalBtn, 3, 0);
            Controls.Add(row3Grid);

            // Translate Row (Fluid 3-column TableLayoutPanel)
            int row4Top = row3Top + 38;
            var transGrid = new TableLayoutPanel
            {
                ColumnCount = 3,
                RowCount = 1,
                Location = new Point(pad, row4Top),
                Size = new Size(innerW, 31),
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            transGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96f));
            transGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            transGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            transGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var transLabel = new Label
            {
                Text = "🌐 Translate:",
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            transGrid.Controls.Add(transLabel, 0, 0);

            _langCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 3, 8, 2)
            };
            _langCombo.Items.AddRange(new object[] { "English", "Spanish", "French", "German", "Arabic", "Hindi", "Malayalam", "Japanese", "Chinese" });
            _langCombo.SelectedIndex = 0;
            transGrid.Controls.Add(_langCombo, 1, 0);

            var transBtn = CreateFluidButton("Translate", CardBg, GoldAccent, new Padding(0));
            transBtn.Click += async (s, e) => await RunActionAsync("translate");
            transGrid.Controls.Add(transBtn, 2, 0);
            Controls.Add(transGrid);

            // 6. AI Output Preview Area (Flexes vertically & horizontally on resize)
            int outTop = row4Top + 38;
            _statusLabel = new Label
            {
                Text = "AI Suggested WhatsApp Message:",
                ForeColor = GoldAccent,
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                Location = new Point(pad, outTop),
                Size = new Size(innerW, 20),
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(_statusLabel);

            int footerHeight = 86;
            int outBoxTop = outTop + 22;
            int outBoxHeight = Height - outBoxTop - footerHeight - 12;

            _outputBox = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.75f),
                Location = new Point(pad, outBoxTop),
                Size = new Size(innerW, Math.Max(84, outBoxHeight)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(_outputBox);

            // 7. Follow-up Steer Row (Pinned to bottom)
            int steerTop = Height - footerHeight - 4;
            _steerBox = new TextBox
            {
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f),
                Location = new Point(pad, steerTop + 2),
                Size = new Size(innerW - 102, 26),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            _steerBox.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    await TriggerCustomSteerAsync();
                }
            };
            Controls.Add(_steerBox);

            var steerBtn = CreateFlatButton("Refine ↵", new Point(Width - pad - 94, steerTop), new Size(94, 28), CardBg, GoldAccent);
            steerBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            steerBtn.Click += async (s, e) => await TriggerCustomSteerAsync();
            Controls.Add(steerBtn);

            // 8. Bottom Primary Action Footer (Pinned to bottom)
            int footerTop = steerTop + 36;
            _insertBtn = CreateFlatButton("✓ Insert into WhatsApp", new Point(pad, footerTop), new Size(innerW - 204, 38), GoldAccent, Color.FromArgb(16, 18, 22));
            _insertBtn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _insertBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _insertBtn.Click += (s, e) => InsertResultIntoWhatsApp();
            Controls.Add(_insertBtn);

            _copyBtn = CreateFlatButton("📋 Copy", new Point(Width - pad - 196, footerTop), new Size(94, 38), CardBg, TextPrimary);
            _copyBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _copyBtn.Click += (s, e) =>
            {
                string txt = _outputBox.Text.Trim();
                if (!string.IsNullOrEmpty(txt))
                {
                    Clipboard.SetText(txt);
                    _statusLabel.Text = "✓ Copied to clipboard!";
                }
            };
            Controls.Add(_copyBtn);

            _undoBtn = CreateFlatButton("↶ Undo", new Point(Width - pad - 94, footerTop), new Size(94, 38), CardBg, TextMuted);
            _undoBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _undoBtn.Enabled = false;
            _undoBtn.Click += (s, e) => UndoLastInsert();
            Controls.Add(_undoBtn);

            ResumeLayout(true);
        }

        private async Task TriggerCustomSteerAsync()
        {
            string instruction = _steerBox.Text.Trim();
            if (string.IsNullOrEmpty(instruction))
            {
                _statusLabel.Text = "⚠ Type a refinement instruction below (e.g. 'make it shorter', 'add tomorrow 3pm').";
                return;
            }
            if (!string.IsNullOrWhiteSpace(_outputBox.Text) && !_outputBox.Text.StartsWith("Generating"))
            {
                _draftOrReplyNoteBox.Text = _outputBox.Text.Trim();
            }
            await RunActionAsync("custom", instruction);
        }

        private static Button CreateFluidButton(string text, Color backColor, Color foreColor, Padding margin)
        {
            var btn = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = margin,
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderColor = BorderColor;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = backColor == CardBg ? CardHoverBg : backColor;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(48, 56, 70);
            return btn;
        }

        private static Button CreateFlatButton(string text, Point location, Size size, Color backColor, Color foreColor)
        {
            var btn = new Button
            {
                Text = text,
                Location = location,
                Size = size,
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderColor = BorderColor;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = backColor == CardBg ? CardHoverBg : backColor;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(48, 56, 70);
            return btn;
        }

        public void ShowImmediately(Point anchorScreenPos)
        {
            Screen scr = Screen.FromPoint(anchorScreenPos);
            Rectangle work = scr.WorkingArea;
            int x = Math.Min(Math.Max(work.Left + 12, anchorScreenPos.X - Width + 36), work.Right - Width - 12);
            int y = Math.Min(Math.Max(work.Top + 12, anchorScreenPos.Y - Height - 12), work.Bottom - Height - 12);

            if (!Visible)
            {
                Location = new Point(x, y);
            }

            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            Show();
            TopMost = false;
            TopMost = true;
            BringToFront();
            NativeMethods.SetForegroundWindow(Handle);
            Activate();
            _draftOrReplyNoteBox.Focus();
        }

        public void OpenWithSnapshot(WhatsAppContextSnapshot snapshot, Point anchorScreenPos)
        {
            ShowImmediately(anchorScreenPos);
            if (snapshot != null)
            {
                ApplySnapshotToUI(snapshot, true);
            }
        }

        public void ApplyAsyncSnapshot(WhatsAppContextSnapshot snapshot, bool updateDraft)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => ApplySnapshotToUI(snapshot, updateDraft)));
                return;
            }
            ApplySnapshotToUI(snapshot, updateDraft);
        }

        public void RefreshContextNow(bool forceDraftUpdate = false)
        {
            if (_isGenerating) return;
            IntPtr target = (_snapshot != null) ? _snapshot.WindowHandle : IntPtr.Zero;
            var fresh = WhatsAppInspector.CaptureSnapshot(target);
            ApplySnapshotToUI(fresh, forceDraftUpdate);
        }

        public void LiveBackgroundSync(IntPtr currentHwnd)
        {
            if (!Visible || _isGenerating) return;
            var fresh = WhatsAppInspector.CaptureSnapshot(currentHwnd);
            string sig = fresh.GetSignature();
            if (sig != _lastContextSignature)
            {
                ApplySnapshotToUI(fresh, false);
            }
        }

        private void ApplySnapshotToUI(WhatsAppContextSnapshot snapshot, bool updateDraftBox)
        {
            if (snapshot == null) return;
            _snapshot = snapshot;
            _lastContextSignature = snapshot.GetSignature();

            if (updateDraftBox && !string.IsNullOrWhiteSpace(snapshot.DraftText))
            {
                _draftOrReplyNoteBox.Text = snapshot.DraftText;
            }

            var intel = snapshot.Intelligence ?? new ContentIntelligenceProfile();

            string chatTitle = !string.IsNullOrEmpty(snapshot.ContactName)
                ? snapshot.ContactName + (snapshot.IsGroupChat ? " (Group)" : "")
                : (snapshot.IsWhatsApp ? "WhatsApp Desktop Chat" : (snapshot.AppName ?? "WhatsApp Desktop"));

            _contextBadge.Text = "💬 Active Chat: " + chatTitle;

            if (!string.IsNullOrEmpty(snapshot.QuotedReplyContext))
            {
                _incomingPreviewLabel.Text = "↩ Replying to Quote: \"" + snapshot.QuotedReplyContext + "\"";
            }
            else if (!string.IsNullOrEmpty(snapshot.LatestIncomingSummary))
            {
                _incomingPreviewLabel.Text = "📩 Latest Incoming: \"" + snapshot.LatestIncomingSummary + "\"";
            }
            else
            {
                _incomingPreviewLabel.Text = "📩 Ready to draft or polish message for " + chatTitle;
            }

            _intelTagsLabel.Text = string.Format("🧠 Intent: {0}  •  Tone: {1}  •  Lang: {2}",
                intel.DetectedIntent,
                intel.DetectedRegister,
                intel.DetectedLanguage);

            // Highlight recommended primary button dynamically based on content state
            bool hasDraft = !string.IsNullOrWhiteSpace(_draftOrReplyNoteBox.Text);
            if (hasDraft)
            {
                _improveBtn.BackColor = GoldHighlightBg;
                _improveBtn.ForeColor = GoldAccent;
                _improveBtn.FlatAppearance.BorderColor = GoldAccent;

                _writeReplyBtn.BackColor = CardBg;
                _writeReplyBtn.ForeColor = GoldAccent;
                _writeReplyBtn.FlatAppearance.BorderColor = BorderColor;
            }
            else
            {
                _writeReplyBtn.BackColor = GoldHighlightBg;
                _writeReplyBtn.ForeColor = GoldAccent;
                _writeReplyBtn.FlatAppearance.BorderColor = GoldAccent;

                _improveBtn.BackColor = CardBg;
                _improveBtn.ForeColor = TextPrimary;
                _improveBtn.FlatAppearance.BorderColor = BorderColor;
            }
        }

        private void GrabDraftManually()
        {
            RefreshContextNow(true);
            if (_snapshot == null || _snapshot.WindowHandle == IntPtr.Zero) return;
            Hide();
            Thread.Sleep(60);
            string grabbed = WhatsAppInspector.GrabDraftViaClipboard(_snapshot.WindowHandle, _snapshot.ComposeBoxRect);
            Show();
            Activate();
            if (!string.IsNullOrWhiteSpace(grabbed))
            {
                _draftOrReplyNoteBox.Text = grabbed;
                _snapshot.DraftText = grabbed;
                _snapshot.Intelligence = ContentIntelligenceAnalyzer.Analyze(_snapshot);
                ApplySnapshotToUI(_snapshot, false);
                _statusLabel.Text = "✓ Grabbed current draft from WhatsApp compose box.";
            }
            else
            {
                _statusLabel.Text = "Compose box is empty — click '✨ Write Context Reply' or a 1-Click Intent pill.";
            }
        }

        private async Task RunActionAsync(string action, string customInstruction = "")
        {
            if (_isGenerating) return;

            // Always do a fresh UIA context sync right before generating so we have the latest WhatsApp chat messages!
            IntPtr target = (_snapshot != null) ? _snapshot.WindowHandle : IntPtr.Zero;
            _snapshot = WhatsAppInspector.CaptureSnapshot(target);
            ApplySnapshotToUI(_snapshot, false);

            string draft = _draftOrReplyNoteBox.Text.Trim();

            if (string.IsNullOrEmpty(draft) && action != "write-reply" && action != "custom")
            {
                if (!string.IsNullOrEmpty(_snapshot.DraftText))
                {
                    draft = _snapshot.DraftText;
                    _draftOrReplyNoteBox.Text = draft;
                }
                else if (_snapshot.WindowHandle != IntPtr.Zero)
                {
                    Hide();
                    Thread.Sleep(50);
                    draft = WhatsAppInspector.GrabDraftViaClipboard(_snapshot.WindowHandle, _snapshot.ComposeBoxRect);
                    Show();
                    Activate();
                    if (!string.IsNullOrEmpty(draft))
                    {
                        _draftOrReplyNoteBox.Text = draft;
                    }
                }
            }

            if (string.IsNullOrEmpty(draft) && action != "write-reply" && action != "custom")
            {
                _statusLabel.Text = "⚠ No draft found — click '✨ Write Context Reply' or a 1-Click Smart Reply Intent.";
                return;
            }

            string targetLang = _langCombo.SelectedItem != null ? _langCombo.SelectedItem.ToString() : "English";
            string prompt = GeminiClient.BuildAdvancedPrompt(action, _snapshot, draft, customInstruction, targetLang);

            _isGenerating = true;
            _statusLabel.Text = "✨ ZenWrite AI is analyzing chat context & drafting...";
            _outputBox.Text = "Generating context-aware WhatsApp response...";

            try
            {
                double temp = action == "grammar" ? 0.15 : 0.35;
                string result = await GeminiClient.GenerateAsync(prompt, temp);
                _outputBox.Text = result;
                _statusLabel.Text = "✓ Context-aware message ready! Click '✓ Insert into WhatsApp' below.";
            }
            catch (Exception ex)
            {
                _outputBox.Text = "";
                _statusLabel.Text = "⚠ Error: " + ex.Message;
            }
            finally
            {
                _isGenerating = false;
            }
        }

        private void InsertResultIntoWhatsApp()
        {
            string finalMsg = _outputBox.Text.Trim();
            if (string.IsNullOrEmpty(finalMsg))
            {
                MessageBox.Show("Generate or type a message in the AI preview box first.", "ZenWrite AI");
                return;
            }

            _lastInsertedBackup = _draftOrReplyNoteBox.Text;
            _undoBtn.Enabled = true;
            _undoBtn.ForeColor = GoldAccent;

            Hide();
            IntPtr target = (_snapshot != null) ? _snapshot.WindowHandle : IntPtr.Zero;
            Rectangle rect = (_snapshot != null) ? _snapshot.ComposeBoxRect : Rectangle.Empty;
            WhatsAppInspector.InsertTextIntoComposeBox(target, rect, finalMsg, true);
        }

        private void UndoLastInsert()
        {
            IntPtr target = (_snapshot != null) ? _snapshot.WindowHandle : IntPtr.Zero;
            Rectangle rect = (_snapshot != null) ? _snapshot.ComposeBoxRect : Rectangle.Empty;
            Hide();
            WhatsAppInspector.InsertTextIntoComposeBox(target, rect, _lastInsertedBackup ?? "", true);
        }

        public void PromptForApiKey()
        {
            using (var dlg = new Form
            {
                Text = "ZenWrite AI — Gemini API Key Settings",
                Size = new Size(440, 190),
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                TopMost = true,
                BackColor = SurfaceBg,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.25f)
            })
            {
                var lbl = new Label
                {
                    Text = "Paste your Gemini API Key(s) (comma-separated for failover):",
                    Location = new Point(14, 16),
                    AutoSize = true,
                    ForeColor = GoldAccent
                };
                var box = new TextBox
                {
                    Text = SettingsManager.LoadApiKey(),
                    Location = new Point(14, 42),
                    Size = new Size(396, 26),
                    BackColor = InputBg,
                    ForeColor = TextPrimary,
                    BorderStyle = BorderStyle.FixedSingle
                };
                var saveBtn = CreateFlatButton("Save Key", new Point(236, 95), new Size(84, 32), GoldAccent, Color.Black);
                var cancelBtn = CreateFlatButton("Cancel", new Point(326, 95), new Size(84, 32), CardBg, TextPrimary);

                saveBtn.Click += (s, e) =>
                {
                    SettingsManager.SaveApiKey(box.Text.Trim());
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };
                cancelBtn.Click += (s, e) => dlg.Close();

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(box);
                dlg.Controls.Add(saveBtn);
                dlg.Controls.Add(cancelBtn);
                dlg.ShowDialog(this);
            }
        }
    }

    internal class HotkeyWindow : NativeWindow, IDisposable
    {
        private readonly Action _onHotkey;
        public HotkeyWindow(Action onHotkey)
        {
            _onHotkey = onHotkey;
            CreateHandle(new CreateParams());
            NativeMethods.RegisterHotKey(Handle, 9001, NativeMethods.MOD_ALT, (uint)Keys.W);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                if (_onHotkey != null) _onHotkey();
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            NativeMethods.UnregisterHotKey(Handle, 9001);
            DestroyHandle();
        }
    }

    internal class TrayApplicationContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly FloatingWandForm _wandForm;
        private readonly PopoverForm _popoverForm;
        private readonly HotkeyWindow _hotkeyWindow;
        private readonly System.Windows.Forms.Timer _trackTimer;
        private readonly EventWaitHandle _showEvent;

        private IntPtr _lastTargetHwnd = IntPtr.Zero;
        private bool _alwaysShowAllApps = true;
        private int _tickCounter = 0;

        public TrayApplicationContext(EventWaitHandle showEvent)
        {
            _showEvent = showEvent;
            _popoverForm = new PopoverForm();
            _wandForm = new FloatingWandForm(OnWandTriggered);
            _hotkeyWindow = new HotkeyWindow(OnWandTriggered);

            var menu = new ContextMenuStrip();
            var openItem = new ToolStripMenuItem("✨ Open ZenWrite AI Popover (Alt+W)");
            openItem.Font = new Font(menu.Font, FontStyle.Bold);
            openItem.Click += (s, e) => ShowPopoverOnScreen();

            var launchWaItem = new ToolStripMenuItem("💬 Launch WhatsApp Desktop App");
            launchWaItem.Click += (s, e) =>
            {
                try { Process.Start("whatsapp:"); } catch { }
            };

            var allAppsItem = new ToolStripMenuItem("Always Show Floating Wand on Screen")
            {
                CheckOnClick = true,
                Checked = true
            };
            allAppsItem.CheckedChanged += (s, e) => _alwaysShowAllApps = allAppsItem.Checked;

            var resetPosItem = new ToolStripMenuItem("Reset Floating Wand Position");
            resetPosItem.Click += (s, e) => _wandForm.ResetOffset();

            var keyItem = new ToolStripMenuItem("🔑 Configure Gemini API Key...");
            keyItem.Click += (s, e) => _popoverForm.PromptForApiKey();

            var exitItem = new ToolStripMenuItem("Exit ZenWrite Desktop Wand");
            exitItem.Click += (s, e) => ExitThread();

            menu.Items.Add(openItem);
            menu.Items.Add(launchWaItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(allAppsItem);
            menu.Items.Add(resetPosItem);
            menu.Items.Add(keyItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = CreateGoldWandIcon(),
                Text = "ZenWrite AI — WhatsApp Desktop Wand (Alt+W)",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.Click += (s, e) =>
            {
                var me = e as MouseEventArgs;
                if (me == null || me.Button == MouseButtons.Left)
                {
                    ShowPopoverOnScreen();
                }
            };

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            _wandForm.Location = new Point(work.Right - 70, work.Bottom - 70);
            _wandForm.Show();

            bool initialShown = false;
            _trackTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _trackTimer.Tick += (s, e) =>
            {
                if (_popoverForm.IsResizing) return;

                if (!initialShown)
                {
                    initialShown = true;
                    ShowPopoverOnScreen();
                }
                if (_showEvent != null && _showEvent.WaitOne(0))
                {
                    ShowPopoverOnScreen();
                }

                _tickCounter++;
                int dockModulo = _popoverForm.Visible ? 5 : 3;
                if (_tickCounter % dockModulo == 0)
                {
                    UpdateWandDockPosition();
                }

                if (_tickCounter % 12 == 0 && _popoverForm.Visible)
                {
                    IntPtr target = _lastTargetHwnd;
                    Task.Run(() =>
                    {
                        var fresh = WhatsAppInspector.CaptureSnapshot(target);
                        _popoverForm.ApplyAsyncSnapshot(fresh, false);
                    });
                }
            };
            _trackTimer.Start();
        }

        private void ShowPopoverOnScreen()
        {
            try
            {
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                if (!_wandForm.Visible ||
                    _wandForm.Left < work.Left ||
                    _wandForm.Top < work.Top ||
                    _wandForm.Right > work.Right + 20 ||
                    _wandForm.Bottom > work.Bottom + 20)
                {
                    _wandForm.Location = new Point(work.Right - 70, work.Bottom - 70);
                    _wandForm.Show();
                }

                // 1. Show the Popover Window IMMEDIATELY (0ms latency, never blocked by UIA!)
                _popoverForm.ShowImmediately(_wandForm.Location);

                // 2. Capture WhatsApp Desktop context asynchronously in the background
                IntPtr preferred = _lastTargetHwnd;
                Task.Run(() =>
                {
                    IntPtr waHwnd = WhatsAppInspector.FindVisibleWhatsAppWindow();
                    IntPtr target = waHwnd != IntPtr.Zero ? waHwnd : preferred;
                    var snapshot = WhatsAppInspector.CaptureSnapshot(target);
                    _popoverForm.ApplyAsyncSnapshot(snapshot, true);
                });
            }
            catch { }
        }

        private void UpdateWandDockPosition()
        {
            try
            {
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                IntPtr waHwnd = WhatsAppInspector.FindVisibleWhatsAppWindow();
                if (waHwnd != IntPtr.Zero)
                {
                    _lastTargetHwnd = waHwnd;
                    NativeMethods.RECT r;
                    if (NativeMethods.GetWindowRect(waHwnd, out r))
                    {
                        int baseX = r.Right - 118 + _wandForm.ManualOffset.X;
                        int baseY = r.Bottom - 56 + _wandForm.ManualOffset.Y;
                        // Clamp strictly inside screen working area so it never goes off-screen!
                        baseX = Math.Min(Math.Max(work.Left + 10, baseX), work.Right - _wandForm.Width - 10);
                        baseY = Math.Min(Math.Max(work.Top + 10, baseY), work.Bottom - _wandForm.Height - 10);
                        Point newLoc = new Point(baseX, baseY);

                        if (_wandForm.Location != newLoc)
                        {
                            _wandForm.Location = newLoc;
                        }
                        if (!_wandForm.Visible)
                        {
                            _wandForm.Show();
                        }
                        return;
                    }
                }

                if (_alwaysShowAllApps)
                {
                    if (_wandForm.Left < work.Left || _wandForm.Top < work.Top)
                    {
                        _wandForm.Location = new Point(work.Right - 70, work.Bottom - 70);
                    }
                    if (!_wandForm.Visible)
                    {
                        _wandForm.Show();
                    }
                }
                else
                {
                    if (_wandForm.Visible && !_popoverForm.Visible)
                    {
                        _wandForm.Hide();
                    }
                }
            }
            catch { }
        }

        private void OnWandTriggered()
        {
            try
            {
                if (_popoverForm.Visible)
                {
                    _popoverForm.Hide();
                    return;
                }
                ShowPopoverOnScreen();
            }
            catch { }
        }

        private static Icon CreateGoldWandIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var bg = new SolidBrush(Color.FromArgb(24, 28, 34)))
                using (var pen = new Pen(Color.FromArgb(212, 175, 55), 2f))
                {
                    g.FillEllipse(bg, 1, 1, 29, 29);
                    g.DrawEllipse(pen, 1, 1, 29, 29);
                }
                using (var wandPen = new Pen(Color.FromArgb(245, 208, 97), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(wandPen, 9, 22, 21, 10);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        protected override void ExitThreadCore()
        {
            _trackTimer.Stop();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _hotkeyWindow.Dispose();
            _wandForm.Close();
            _popoverForm.Close();
            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                int currentPid = Process.GetCurrentProcess().Id;
                foreach (Process p in Process.GetProcessesByName("ZenWrite-WhatsApp-Wand"))
                {
                    if (p.Id != currentPid)
                    {
                        try
                        {
                            p.Kill();
                            p.WaitForExit(600);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            NativeMethods.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayApplicationContext(null));
        }
    }
}
