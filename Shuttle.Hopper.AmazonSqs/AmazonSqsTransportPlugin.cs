using Amazon.Runtime;
using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.AmazonSqs;

[assembly: TransportPlugin(typeof(AmazonSqsTransportPlugin))]

namespace Shuttle.Hopper.AmazonSqs;

public class AmazonSqsTransportPlugin : ITransportPlugin
{
    public string Scheme => "amazonsqs";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseAmazonSqs(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, amazonSqsOptions =>
                {
                    section.Bind(amazonSqsOptions);

                    amazonSqsOptions.AwsCredentials = GetCredentials(section);
                });
            }
        });
    }

    // `AWSCredentials` is abstract and can therefore not be bound. When there are no keys the default credential provider
    // chain of the AWS SDK is used.
    private static AWSCredentials? GetCredentials(IConfiguration section)
    {
        var accessKey = section["AccessKey"];
        var secretKey = section["SecretKey"];
        var sessionToken = section["SessionToken"];

        if (string.IsNullOrWhiteSpace(accessKey) && string.IsNullOrWhiteSpace(secretKey))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(sessionToken)
            ? new BasicAWSCredentials(accessKey, secretKey)
            : new SessionAWSCredentials(accessKey, secretKey, sessionToken);
    }
}
