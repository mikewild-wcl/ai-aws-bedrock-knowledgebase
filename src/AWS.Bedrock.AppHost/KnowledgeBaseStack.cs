using Amazon;
using Amazon.CDK.AWS.Bedrock;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.OpenSearchServerless;
using Amazon.CDK.AWS.S3;
using Constructs;
using System.Diagnostics.CodeAnalysis;
using static Amazon.CDK.AWS.OpenSearchServerless.CfnIndex;

namespace AWS.Bedrock.AppHost;

internal sealed class KnowledgeBaseStack : Amazon.CDK.Stack
{
    //Declare the properties for Stack outputs
    public string BucketName { get; private set; }
    public string BedrockRoleArn { get; private set; }
    public string KnowledgeBaseId { get; set; }
    public string DataSourceId { get; set; }

    [SuppressMessage("Performance", "CA1861:Avoid constant arrays as arguments", Justification = "<Pending>")]
    public KnowledgeBaseStack(Construct scope, string id, RegionEndpoint region) : base(scope, id)
    {
        // Create Amazon S3 bucket for storing the data
        var bucket = new Bucket(this, "AnyCompanySupportDataBucket", new BucketProps
        {
            Versioned = true,
            PublicReadAccess = false,
            BlockPublicAccess = BlockPublicAccess.BLOCK_ALL
        });

        // Create IAM role for Bedrock to access S3 and OpenSearch
        var bedrockRole = new Role(this, "BedrockKnowledgeBaseRole", new RoleProps
        {
            AssumedBy = new ServicePrincipal("bedrock.amazonaws.com"),
            Description = "Role for Bedrock Knowledge Base to access S3 and OpenSearch",
            InlinePolicies = new Dictionary<string, PolicyDocument>
            {
                { 
                    "BedrockAccessPolicy", new PolicyDocument(new PolicyDocumentProps
                    {
                        Statements =
                        [
                            new PolicyStatement(new PolicyStatementProps
                            {
                                Actions = ["bedrock:InvokeModel"],
                                Resources = [$"arn:aws:bedrock:{region.SystemName}::foundation-model/amazon.titan-embed-text-v2:0"]
                            })
                        ]
                    })
                },
                { 
                    "OpenSearchAccessPolicy", new PolicyDocument(new PolicyDocumentProps
                    {
                        Statements =
                        [
                            new PolicyStatement(new PolicyStatementProps
                            {
                                Actions = 
                                    [
                                        "aoss:APIAccessAll"
                                    ],
                                Resources = ["*"]
                            })
                        ]
                    })
                }
            }
        });

        // Grant permissions to the role
        bucket.GrantReadWrite(bedrockRole);

        // Create OpenSearch Serverless Encryption Policy
        var encryptionPolicy = new CfnSecurityPolicy(this, "AnyCompanyEncryptionPolicy", new CfnSecurityPolicyProps
        {
            Name = "any-company-encryption-policy",
            Type = "encryption",
            Description = "Encryption policy for AnyCompany Support collection",
            Policy =
                """
                {
                  "Rules": [
                    {
                      "ResourceType": "collection",
                      "Resource": [ "collection/any-company-support-collection" ]
                    }
                  ],
                  "AWSOwnedKey": true
                }
                """
        });

        // Create OpenSearch Serverless Network Policy
        var networkPolicy = new CfnSecurityPolicy(this, "AnyCompanyNetworkPolicy", new CfnSecurityPolicyProps
        {
            Name = "any-company-network-policy",
            Type = "network",
            Description = "Network policy for AnyCompany Support collection",
            Policy =
                """
                [
            
                  {
                    "Rules": [
                      {
                        "ResourceType": "collection",
                        "Resource": [ "collection/any-company-support-collection" ]
                      }
                    ],
                    "AllowFromPublic": true
                  }
                ]
                """
        });

        // Create OpenSearch Serverless Access Policy with improved permissions
        var accessPolicy = new CfnAccessPolicy(this, "AnyCompanyAccessPolicy", new CfnAccessPolicyProps
        {
            Name = "any-company-access-policy",
            Description = "Access policy for AnyCompany Support collection",
            Type = "data",
            Policy = 
                $$"""
                [
                  {
                    "Rules": [
                      {
                        "ResourceType": "collection",
                        "Resource": [ "collection/any-company-support-collection" ],
                        "Permission": [ "aoss:DescribeCollectionItems", "aoss:CreateCollectionItems", "aoss:UpdateCollectionItems" ]
                      },
                      {
                        "ResourceType": "index",
                        "Resource": [ "index/any-company-support-collection/*" ],
                        "Permission": [ 
                          "aoss:CreateIndex",
                          "aoss:UpdateIndex",
                          "aoss:DeleteIndex",
                          "aoss:DescribeIndex",
                          "aoss:ReadDocument",
                          "aoss:WriteDocument"
                        ]
                      }
                    ],
                    "Principal": [
                      "arn:aws:iam::{{this.Account}}:role/Admin",
                      "arn:aws:iam::{{this.Account}}:root",
                      "{{bedrockRole.RoleArn}}"
                    ]
                  }
                ]
                """
        });

        // Create OpenSearch Serverless Collection with vector search configuration
        var collection = new CfnCollection(this, "AnyCompanySupportCollection", new CfnCollectionProps
        {
            Name = "any-company-support-collection",
            Type = "VECTORSEARCH",
        });

        // Add dependency to ensure policies are created before the collection
        collection.AddDependency(encryptionPolicy);
        collection.AddDependency(accessPolicy);
        collection.AddDependency(networkPolicy);

        //Create a OpenSearch Serverless Index with vector mappings
        var index = new CfnIndex(this, "AnyCompanySupportIndex", new CfnIndexProps
        {
            IndexName = "bedrock-knowledge-base-default-index",
            CollectionEndpoint = collection.AttrCollectionEndpoint,
            Mappings = new MappingsProperty
            {
                Properties = new Dictionary<string, object>
                {
                    ["AMAZON_BEDROCK_TEXT"] = new PropertyMappingProperty
                    {
                        Type = "text",
                        Index = true,
                    },
                    ["AMAZON_BEDROCK_METADATA"] = new PropertyMappingProperty
                    {
                        Type = "text",
                        Index = false,
                    },
                    ["bedrock-knowledge-base-default-vector"] = new PropertyMappingProperty
                    {
                        Type = "knn_vector",
                        Dimension = 1024,
                        Method = new MethodProperty
                        {
                            Name = "hnsw",
                            Engine = "faiss",
                            SpaceType = "l2",
                            Parameters = new ParametersProperty
                            {
                                M = 16,
                                EfConstruction = 512,
                            }
                        }
                    }
                }
            },
            Settings = new IndexSettingsProperty
            {
                Index = new IndexProperty
                {
                    Knn = true,
                    KnnAlgoParamEfSearch = 512
                }
            },
        });

        index.AddDependency(collection);

        // Create Bedrock Knowledge Base with OpenSearch Serverless as the storage configuration
        var knowledgeBase = new CfnKnowledgeBase(this, "AnyCompanySupportKnowledgeBase", new CfnKnowledgeBaseProps
        {
            Name = "AnyCompanySupportKnowledgeBase",
            Description = $"Knowledge Base for AnyCompany Support. It uses the {index.CollectionEndpoint} as its storage configuration.",
            RoleArn = bedrockRole.RoleArn,
            KnowledgeBaseConfiguration = new CfnKnowledgeBase.KnowledgeBaseConfigurationProperty
            {
                Type = "VECTOR",
                VectorKnowledgeBaseConfiguration = new CfnKnowledgeBase.VectorKnowledgeBaseConfigurationProperty
                {
                    EmbeddingModelArn = $"arn:aws:bedrock:{region.SystemName}::foundation-model/amazon.titan-embed-text-v2:0",
                }
            },
            StorageConfiguration = new CfnKnowledgeBase.StorageConfigurationProperty
            {
                Type = "OPENSEARCH_SERVERLESS",
                OpensearchServerlessConfiguration = new CfnKnowledgeBase.OpenSearchServerlessConfigurationProperty
                {
                    CollectionArn = collection.AttrArn,
                    FieldMapping = new CfnKnowledgeBase.OpenSearchServerlessFieldMappingProperty
                    {
                        MetadataField = "AMAZON_BEDROCK_METADATA",
                        TextField = "AMAZON_BEDROCK_TEXT",
                        VectorField = "bedrock-knowledge-base-default-vector"
                    },
                    VectorIndexName = index.IndexName,
                }
            }
        });

        knowledgeBase.AddDependency(index);

        // Create Data Source for the Knowledge Base. It uses the Amazon S3 bucket as the data source.
        var dataSource = new CfnDataSource(this, "AnyCompanySupportDataSource", new CfnDataSourceProps
        {
            Name = "AnyCompanySupportDataSource",
            Description = "Data Source for AnyCompany Support Knowledge Base",
            KnowledgeBaseId = knowledgeBase.AttrKnowledgeBaseId,
            DataSourceConfiguration = new CfnDataSource.DataSourceConfigurationProperty
            {
                Type = "S3",
                S3Configuration = new CfnDataSource.S3DataSourceConfigurationProperty
                {
                    BucketArn = bucket.BucketArn
                }
            }
        });

        dataSource.AddDependency(knowledgeBase);

        // Stack Outputs
        BucketName = bucket.BucketName;
        BedrockRoleArn = bedrockRole.RoleArn;
        KnowledgeBaseId = knowledgeBase.AttrKnowledgeBaseId;
        DataSourceId = dataSource.AttrDataSourceId;
    }
}
