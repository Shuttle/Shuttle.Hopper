# Local Amazon SQS (ElasticMQ) for the fixtures

The fixtures use [ElasticMQ](https://github.com/softwaremill/elasticmq), an SQS-compatible message queue, at
`http://localhost:9324` with dummy `test`/`test` credentials and the `us-east-1` region (see `AmazonSqsConfiguration.cs`).

## Option 1: docker compose

From this folder:

```bash
docker compose up -d
docker compose down     # stop and remove when done
```

## Option 2: individual container

```bash
docker run -d --name shuttle-hopper-elasticmq -p 9324:9324 -p 9325:9325 softwaremill/elasticmq-native:latest
```

The ElasticMQ UI is available at <http://localhost:9325>.

Clean up:

```bash
docker rm -f shuttle-hopper-elasticmq
```
