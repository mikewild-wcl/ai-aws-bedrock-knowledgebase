## AWS Bedrock Aspire app

Based on: [Building AI-Ready Applications with Amazon Bedrock and .NET Aspire](https://aws.amazon.com/blogs/dotnet/building-ai-ready-applications-with-amazon-bedrock-and-net-aspire/)

Prerequisites:

- AWS Toolkit with Amazon Q must be installed in your VS extensions.
- aws cli
- aws cdk

- To install AWS cli
    ```
    winget install -e --id Amazon.AWSCLI
    ```

- To set up AWS CDK, first install the CDK if you don't already have it. See [AWS CDK CLI reference](https://docs.aws.amazon.com/cdk/v2/guide/cli.html)
    ```
    npm install -g aws-cdk
    ```

Started with an empty Aspire app 
    ```
    dotnet new aspire-empty-starter -n AWS.Bedrock -o c:/dev/tutorials/aws-bedrock
    ```

Needs these packages in the AppHost::
 - Aspire.Hosting.AWS
 - Amazon.CDK.Lib

Setup code is in `KnowledgeBaseStack.cs` and setup is called from `AppHost.cs`.

Check that you are signed into AWS CLI with the right account:
    ```
    aws sts get-caller-identity
    ```
This will give you your account identifier which you can use in the next stepwhich is to bootstrap the environment. 
Make sure you are in the AppHost directory (`cd .\src\AWS.Bedrock.AppHost\`) and run:
    ```
    cdk bootstrap --tags project=bedrock_knowledgebase aws://<your-account-id>/<region> --toolkit-stack-name CDKToolkitBedrockKB
    ```

If you get an error saying "Assembly AWSSDK.Signin could not be found or loaded" then make sure the latest version of the AWS Toolkit with Amazon Q is installed in your VS extensions.
But that didn't seem to help so I added the nuget package to the AppHost project.

After several failed attempts I added `--toolkit-stack-name CDKToolKit` (the name has since changed to CDKToolkitBedrockKB), went to the AWS portal where I deleted the cdk stack and S3 bucket that had been created, and tried again.

https://stackoverflow.com/questions/68643349/cdk-deploy-not-recognizing-my-bootstrap-and-ssm-parameter

There were also errors at runtime saying ".AmazonCloudFormationException: Unable to fetch parameters [/cdk-bootstrap//version] from parameter store for this account.".
These might be caused by a region mis-match.
https://stackoverflow.com/questions/62160905/how-do-i-configure-cdk-to-deploy-to-the-correct-region

The final change that fixed errors in building and deploying the stack was to add the region to the `cdk.json` file:
```
"arn:aws:iam::{{this.Account}}:root"
```

I've added the region as a parameter for the AppHost and used that instead of the default us-east-1 that was in the code. The region needs to be passed into the KnowledgeBaseStack so it can be used in constructing the stack.

## Other AWS issues

Assembly `AWSSDK.Signin` could not be found or loaded. This assembly must be available at runtime to use Amazon.Runtime.Internal.SigninServiceClientHelpers.
    - fixed by adding the nuget package to the API projects.


## Uploading data to the knowledge base

Upload data to the Amazon S3 bucket created by the AWS CDK stack. [Supported formats](https://docs.aws.amazon.com/bedrock/latest/userguide/knowledge-base-ds.html) include .md, .pdf, .txt, .docx and .xlsx.

## Cleanup

Remove the CDK stack:
```
aws cloudformation delete-stack --stack-name Aspire-KB
aws cloudformation delete-stack --stack-name CDKToolkitBedrockKB
```

Remove s3 buckets
```
aws s3 ls
aws s3 rb s3://<bucket-name> --force

aws s3 rb s3://aspire-kb-anycompanysupportdatabucketef1ca27d-xpax9zitaqzg --force
aws s3 rb s3://cdk-hnb659fds-assets-251522455144-eu-west-2
```
## References

- [AWS Local Development with .NET Aspire](https://codewithmukesh.com/blog/aws-local-development-with-dotnet-aspire/)
- [Amazon Bedrock documentation](https://docs.aws.amazon.com/bedrock/latest/userguide/what-is-bedrock.html)
- [Amazon Bedrock Knowledge Bases](https://aws.amazon.com/bedrock/knowledge-bases/)
- [Amazon OpenSearch Serverless](https://aws.amazon.com/opensearch-service/features/serverless/)

