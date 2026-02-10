using Amazon.BedrockAgent;
using Amazon.BedrockAgent.Model;
using Amazon.BedrockAgentRuntime;
using Amazon.BedrockAgentRuntime.Model;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var knowledgeBaseId = builder.Configuration["KnowledgeBaseId"] ?? throw new InvalidOperationException("KnowledgeBaseId is not set in configuration");
var dataSourceId = builder.Configuration["DataSourceId"] ?? throw new InvalidOperationException("DataSourceId is not set in configuration");

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton<IAmazonBedrockAgent, AmazonBedrockAgentClient>();
builder.Services.AddSingleton<IAmazonBedrockAgentRuntime, AmazonBedrockAgentRuntimeClient>();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseHealthChecks("/health");

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/sync", async (IAmazonBedrockAgent bedrockAgent) =>
{
    var startIngestionJobRequest = new StartIngestionJobRequest
    {
        KnowledgeBaseId = knowledgeBaseId,
        DataSourceId = dataSourceId
    };

    var startIngestionJobResponse = await bedrockAgent.StartIngestionJobAsync(startIngestionJobRequest);
    
    return Results.Ok();
})
    .WithName("SyncData");

app.MapGet("/query", async (string textToSearch, IAmazonBedrockAgentRuntime bedrockAgentRuntime) =>
{
    var queryRequest = new RetrieveRequest
    {
        KnowledgeBaseId = knowledgeBaseId,
        RetrievalQuery = new KnowledgeBaseQuery { Text = textToSearch },
        //GuardrailConfiguration - Optional Guardrail for retrieving results
    };

    var queryResponse = await bedrockAgentRuntime.RetrieveAsync(queryRequest);
    StringBuilder responseBuilder = new();
    queryResponse.RetrievalResults.ForEach(result =>
    {
        responseBuilder.AppendLine(result.Content.Text);
    });

    return Results.Ok(responseBuilder.ToString());
});

await app.RunAsync().ConfigureAwait(true);
