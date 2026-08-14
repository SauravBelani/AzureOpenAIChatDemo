using System.ClientModel;
using Azure.AI.OpenAI;
using AzureOpenAIChatDemo.Configuration;
using AzureOpenAIChatDemo.Middleware;
using AzureOpenAIChatDemo.Services;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Azure OpenAI Chat Demo API",
        Version = "v1",
        Description = "A demo ASP.NET Core Web API that calls Azure OpenAI Chat Completions."
    });

    var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{builder.Environment.ApplicationName}.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services
    .AddOptions<AzureOpenAIOptions>()
    .Bind(builder.Configuration.GetSection(AzureOpenAIOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(options.Endpoint) &&
            !string.IsNullOrWhiteSpace(options.ApiKey) &&
            !string.IsNullOrWhiteSpace(options.DeploymentName),
        "AzureOpenAI:Endpoint, ApiKey, and DeploymentName must be configured.")
    .ValidateOnStart();

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<AzureOpenAIOptions>>().Value;
    var endpoint = NormalizeAzureOpenAIEndpoint(options.Endpoint);
    var clientOptions = new AzureOpenAIClientOptions();

    return new AzureOpenAIClient(endpoint, new ApiKeyCredential(options.ApiKey), clientOptions);
});

static Uri NormalizeAzureOpenAIEndpoint(string endpoint)
{
    if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
    {
        throw new InvalidOperationException(
            "AzureOpenAI:Endpoint must be a valid absolute URI, e.g. https://your-resource.openai.azure.com/ or https://your-resource.services.ai.azure.com/");
    }

    // Foundry project URLs (.../api/projects/{name}) are not valid for AzureOpenAIClient.
    // Use the resource host only: https://{resource}.services.ai.azure.com
    if (uri.Host.Contains("services.ai.azure.com", StringComparison.OrdinalIgnoreCase) ||
        uri.AbsolutePath.Contains("/api/projects/", StringComparison.OrdinalIgnoreCase))
    {
        return new Uri($"https://{uri.Host}");
    }

    return uri;
}

builder.Services.AddScoped<IConversationHistoryCompactor, ConversationHistoryCompactor>();
builder.Services.AddScoped<IOpenAIService, OpenAIService>();

builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());

builder.Services.AddLogging();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    }
});

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Azure OpenAI Chat Demo v1");
    options.RoutePrefix = "swagger";
});

app.UseHttpsRedirection();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
