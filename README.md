# Azure OpenAI Chat Demo (.NET 10)

A simple ASP.NET Core Web API that demonstrates **Azure OpenAI Chat Completions** using the official `Azure.AI.OpenAI` SDK, dependency injection, Swagger, validation, exception middleware, and SSE streaming.

## Features

- Browser chat UI at `/`
- `POST /api/chat` — non-streaming chat completion
- `POST /api/chat/stream` — Server-Sent Events (SSE) streaming
- Conversation history support
- Automatic conversation-history summarization (keeps prompts from growing without bound)
- System prompt: *"You are a helpful .NET expert."*
- Strongly typed configuration (`AzureOpenAIOptions`)
- XML comments + Swagger UI at `/swagger`
- Request validation
- Global exception middleware
- Health endpoint: `GET /health`

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- An [Azure OpenAI](https://learn.microsoft.com/azure/ai-services/openai/overview) resource with a chat model deployment (e.g. `gpt-4o-mini`, `gpt-5-mini`)

## Project structure

```
AzureOpenAIChatDemo/
├── Controllers/
│   └── ChatController.cs
├── Services/
│   ├── IOpenAIService.cs
│   ├── OpenAIService.cs
│   ├── IConversationHistoryCompactor.cs
│   └── ConversationHistoryCompactor.cs
├── Models/
│   ├── ChatRequest.cs
│   ├── ChatResponse.cs
│   ├── ChatStreamResult.cs
│   └── ErrorResponse.cs
├── Configuration/
│   ├── AzureOpenAIOptions.cs
│   └── HistorySummarizationOptions.cs
├── Middleware/
│   └── ExceptionHandlingMiddleware.cs
├── wwwroot/                 # Chat UI
├── Program.cs
├── appsettings.json
└── README.md
```

## Setup

### 1. Clone / open the project

```bash
cd AzureOpenAIChatDemo
```

### 2. Configure Azure OpenAI

Edit `appsettings.json` (or preferably `appsettings.Development.json` / user secrets):

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://YOUR-RESOURCE.openai.azure.com/",
    "ApiKey": "YOUR_API_KEY",
    "DeploymentName": "YOUR_DEPLOYMENT_NAME",
    "SystemPrompt": "You are a helpful .NET expert.",
    "HistorySummarization": {
      "Enabled": true,
      "MaxHistoryMessages": 4,
      "KeepRecentMessages": 2,
      "MaxHistoryCharacters": 1500
    }
  }
}
```

**Endpoint tips**

| Resource type | Use this Endpoint |
|---|---|
| Classic Azure OpenAI | `https://YOUR-RESOURCE.openai.azure.com/` |
| Azure AI Foundry | `https://YOUR-RESOURCE.services.ai.azure.com` |

Do **not** paste a Foundry *project* URL (`.../api/projects/...`) — that causes `HTTP 400 API version not supported` with `AzureOpenAIClient`. The app normalizes project URLs to the resource host automatically.

This demo uses `Azure.AI.OpenAI` **2.9.0-beta.1** so newer Foundry / GPT-5 deployments work.

**Recommended (user secrets):**

```bash
dotnet user-secrets init
dotnet user-secrets set "AzureOpenAI:Endpoint" "https://YOUR-RESOURCE.services.ai.azure.com"
dotnet user-secrets set "AzureOpenAI:ApiKey" "YOUR_API_KEY"
dotnet user-secrets set "AzureOpenAI:DeploymentName" "YOUR_DEPLOYMENT_NAME"
```

> The API validates configuration on startup. Empty Endpoint / ApiKey / DeploymentName will prevent the app from starting.

### 3. Restore and run

```bash
dotnet restore
dotnet run
```

The chat UI opens at the root URL, typically:

- Chat UI: `https://localhost:7xxx/`
- Swagger: `https://localhost:7xxx/swagger`
- Health: `https://localhost:7xxx/health`

Check the exact ports in `Properties/launchSettings.json`.

The UI keeps conversation history in the browser and sends it with each request. When the history grows past the configured limits, the API summarizes older turns into a running `conversationSummary` and keeps only the most recent messages. The on-screen transcript is unchanged; only the prompt sent to Azure OpenAI is compacted. Toggle **Stream** to use SSE (`/api/chat/stream`) or turn it off for a single JSON response (`/api/chat`).

## API usage

### Chat (JSON)

`POST /api/chat`

```json
{
  "message": "Explain Dependency Injection in .NET"
}
```

Response:

```json
{
  "answer": "..."
}
```

### Chat with history

```json
{
  "message": "Give a short code example",
  "history": [
    { "role": "user", "content": "Explain Dependency Injection in .NET" },
    { "role": "assistant", "content": "Dependency Injection is a design pattern..." }
  ]
}
```

When history is compacted, the JSON response also includes:

```json
{
  "answer": "...",
  "conversationSummary": "The user asked about DI in .NET. The assistant explained the pattern and lifetimes.",
  "retainedHistoryCount": 2
}
```

Send `conversationSummary` back on the next request and keep only the last `retainedHistoryCount` items from the history you just sent (plus the current turn).

### Streaming (SSE)

`POST /api/chat/stream`

Same request body as `/api/chat`. Response is `text/event-stream`:

```text
data: {"content":"Dependency"}

data: {"content":" Injection"}

data: {"done":true,"conversationSummary":"...","retainedHistoryCount":2}
```

`conversationSummary` and `retainedHistoryCount` are omitted from the final event when history was not compacted.

#### curl example

```bash
curl -N -X POST "https://localhost:7xxx/api/chat/stream" \
  -H "Content-Type: application/json" \
  -d "{\"message\":\"Explain Dependency Injection in .NET\"}"
```

## Architecture notes

- `AzureOpenAIClient` is registered as a **singleton** (thread-safe, reusable).
- `IOpenAIService` / `OpenAIService` and `IConversationHistoryCompactor` / `ConversationHistoryCompactor` are **scoped**.
- Controllers stay thin; Azure OpenAI calls live in the service layer.
- `ConversationHistoryCompactor` summarizes older turns when message count or character length exceeds `AzureOpenAI:HistorySummarization` limits, then `OpenAIService` sends the summary plus recent turns to the model.
- If summarization itself fails, recent turns are still truncated so the prompt cannot grow without bound.
- `ExceptionHandlingMiddleware` maps Azure / client failures to consistent JSON errors.

## Security notes

- Do **not** commit real API keys.
- Prefer user secrets or environment variables locally.
- Prefer Microsoft Entra ID (`DefaultAzureCredential`) for production instead of API keys.

## License

Demo / sample code — use freely for learning.
