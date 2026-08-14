const messagesEl = document.getElementById("messages");
const statusEl = document.getElementById("status");
const form = document.getElementById("chatForm");
const input = document.getElementById("messageInput");
const sendBtn = document.getElementById("sendBtn");
const stopBtn = document.getElementById("stopBtn");
const clearBtn = document.getElementById("clearBtn");
const streamToggle = document.getElementById("streamToggle");

/** @type {{ role: "user" | "assistant", content: string }[]} */
let history = [];
/** @type {string | null} */
let conversationSummary = null;
let abortController = null;

renderEmptyState();
autoResize();

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  const message = input.value.trim();
  if (!message || abortController) {
    return;
  }

  hideEmptyState();
  appendMessage("user", message);
  history.push({ role: "user", content: message });
  input.value = "";
  autoResize();

  const useStream = streamToggle.checked;
  setBusy(true);
  setStatus(useStream ? "Streaming response…" : "Waiting for response…");

  abortController = new AbortController();
  stopBtn.hidden = false;

  try {
    if (useStream) {
      await sendStreaming(message, abortController.signal);
    } else {
      await sendOnce(message, abortController.signal);
    }
    setStatus("");
  } catch (error) {
    if (error?.name === "AbortError") {
      setStatus("Stopped.");
    } else {
      const detail = error?.message || "Something went wrong.";
      appendMessage("error", detail);
      setStatus("");
      if (history.at(-1)?.role === "user") {
        history.pop();
      }
    }
  } finally {
    abortController = null;
    stopBtn.hidden = true;
    setBusy(false);
    input.focus();
  }
});

stopBtn.addEventListener("click", () => {
  abortController?.abort();
});

clearBtn.addEventListener("click", () => {
  if (abortController) {
    abortController.abort();
  }
  history = [];
  conversationSummary = null;
  messagesEl.innerHTML = "";
  setStatus("");
  renderEmptyState();
  input.focus();
});

input.addEventListener("input", autoResize);

input.addEventListener("keydown", (event) => {
  if (event.key === "Enter" && !event.shiftKey) {
    event.preventDefault();
    form.requestSubmit();
  }
});

function buildPayload(message) {
  return {
    message,
    history: history.slice(0, -1),
    conversationSummary: conversationSummary || undefined,
  };
}

/**
 * Replaces older API history with the server-provided summary window.
 * The visible transcript in the DOM is left unchanged.
 * @param {string | null | undefined} summary
 * @param {number | null | undefined} retainedCount
 */
function applyHistoryCompaction(summary, retainedCount) {
  if (typeof retainedCount !== "number") {
    return;
  }

  const currentUser = history.at(-1);
  const sent = history.slice(0, -1);
  history = sent.slice(-retainedCount);
  if (currentUser) {
    history.push(currentUser);
  }
  if (typeof summary === "string" && summary.trim()) {
    conversationSummary = summary;
  }
}

/**
 * @param {string} message
 * @param {AbortSignal} signal
 */
async function sendOnce(message, signal) {
  const response = await fetch("/api/chat", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(buildPayload(message)),
    signal,
  });

  if (!response.ok) {
    throw new Error(await readError(response));
  }

  const data = await response.json();
  const answer = data.answer ?? "";
  appendMessage("assistant", answer || "(empty response)");
  applyHistoryCompaction(data.conversationSummary, data.retainedHistoryCount);
  history.push({ role: "assistant", content: answer });
}

/**
 * @param {string} message
 * @param {AbortSignal} signal
 */
async function sendStreaming(message, signal) {
  const response = await fetch("/api/chat/stream", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(buildPayload(message)),
    signal,
  });

  if (!response.ok) {
    throw new Error(await readError(response));
  }

  if (!response.body) {
    throw new Error("Streaming is not supported in this browser.");
  }

  const bubble = appendMessage("assistant", "", { streaming: true });
  const contentEl = bubble.querySelector(".content");
  let answer = "";

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";

  while (true) {
    const { value, done } = await reader.read();
    if (done) {
      break;
    }

    buffer += decoder.decode(value, { stream: true });
    const parts = buffer.split("\n\n");
    buffer = parts.pop() ?? "";

    for (const part of parts) {
      const line = part
        .split("\n")
        .map((l) => l.trim())
        .find((l) => l.startsWith("data:"));

      if (!line) {
        continue;
      }

      const payload = line.slice(5).trim();
      if (!payload) {
        continue;
      }

      let event;
      try {
        event = JSON.parse(payload);
      } catch {
        continue;
      }

      if (event.done) {
        applyHistoryCompaction(event.conversationSummary, event.retainedHistoryCount);
        continue;
      }

      if (typeof event.content === "string") {
        answer += event.content;
        contentEl.textContent = answer;
        scrollToBottom();
      }
    }
  }

  bubble.classList.remove("streaming");
  if (!answer) {
    contentEl.textContent = "(empty response)";
  }
  history.push({ role: "assistant", content: answer });
}

/**
 * @param {"user" | "assistant" | "error"} role
 * @param {string} content
 * @param {{ streaming?: boolean }} [options]
 */
function appendMessage(role, content, options = {}) {
  hideEmptyState();

  const el = document.createElement("article");
  el.className = `message ${role}`;
  if (options.streaming) {
    el.classList.add("streaming");
  }

  const roleLabel =
    role === "user" ? "You" : role === "assistant" ? "Assistant" : "Error";

  el.innerHTML = `<span class="role">${roleLabel}</span><div class="content"></div>`;
  el.querySelector(".content").textContent = content;
  messagesEl.appendChild(el);
  scrollToBottom();
  return el;
}

function renderEmptyState() {
  const empty = document.createElement("div");
  empty.className = "empty";
  empty.innerHTML = `
    <h1>Start a conversation</h1>
    <p>Ask about .NET, DI, or Azure OpenAI. Older turns are summarized automatically so follow-ups stay in context without growing the prompt indefinitely.</p>
  `;
  messagesEl.appendChild(empty);
}

function hideEmptyState() {
  messagesEl.querySelector(".empty")?.remove();
}

function setBusy(busy) {
  sendBtn.disabled = busy;
  streamToggle.disabled = busy;
  input.disabled = busy;
}

function setStatus(text) {
  if (!text) {
    statusEl.hidden = true;
    statusEl.textContent = "";
    return;
  }
  statusEl.hidden = false;
  statusEl.textContent = text;
}

function scrollToBottom() {
  messagesEl.scrollTop = messagesEl.scrollHeight;
}

function autoResize() {
  input.style.height = "auto";
  input.style.height = `${Math.min(input.scrollHeight, 160)}px`;
}

/**
 * @param {Response} response
 */
async function readError(response) {
  try {
    const data = await response.json();
    if (data.detail) {
      return data.detail;
    }
    if (data.title) {
      return data.title;
    }
    if (data.errors) {
      return Object.values(data.errors).flat().join(" ");
    }
  } catch {
    // fall through
  }
  return `Request failed (${response.status})`;
}
