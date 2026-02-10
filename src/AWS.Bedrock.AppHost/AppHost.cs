using Amazon;
using AWS.Bedrock.AppHost;
using Scalar.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var regionParameter = builder.AddParameter(name: "region");
var regionName = await regionParameter.Resource.GetValueAsync(default);
var region = RegionEndpoint.GetBySystemName(regionName);

var awsConfig = builder.AddAWSSDKConfig()
    .WithProfile("default")
    .WithRegion(region);

var kbStack = builder.AddAWSCDKStack(
    "AnyCompanySupport-KnowledgeBaseStack",
    scope => new KnowledgeBaseStack(scope, "Aspire-KB", region));

kbStack.AddOutput("BucketName", stack => stack.BucketName)
        .AddOutput("BedrockRoleArn", stack => stack.BedrockRoleArn)
        .AddOutput("KnowledgeBaseId", stack => stack.KnowledgeBaseId)
        .AddOutput("DataSourceId", stack => stack.DataSourceId)
        .WithReference(awsConfig);

var bedrockApi = builder.AddProject<Projects.AWS_Bedrock_Api>("aws-bedrock-api");

var anyCompanyApi = builder.AddProject<Projects.AWS_Bedrock_AnyCompany_Api>("aws-bedrock-anycompany-api")
    .WaitFor(kbStack)
    .WithEnvironment("BucketName", kbStack.GetOutput("BucketName"))
    .WithEnvironment("BedrockRoleArn", kbStack.GetOutput("BedrockRoleArn"))
    .WithEnvironment("KnowledgeBaseId", kbStack.GetOutput("KnowledgeBaseId"))
    .WithEnvironment("DataSourceId", kbStack.GetOutput("DataSourceId"))
    .WithHttpHealthCheck("/health");

builder.AddScalarApiReference(options =>
{
    options
        .PreferHttpsEndpoint()
        .AllowSelfSignedCertificates();
})
    .WithApiReference(bedrockApi)
    .WithApiReference(anyCompanyApi);

await builder.Build().RunAsync().ConfigureAwait(true);
