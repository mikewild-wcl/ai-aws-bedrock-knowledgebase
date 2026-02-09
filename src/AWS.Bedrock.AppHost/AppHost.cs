using Amazon;
using AWS.Bedrock.AppHost;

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

builder.AddProject<Projects.AWS_Bedrock_Api>("aws-bedrock-api");

await builder.Build().RunAsync().ConfigureAwait(true);
