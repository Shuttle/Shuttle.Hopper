# Local Azure Event Hubs (emulator) for the fixtures

The fixtures connect to the
[Event Hubs emulator](https://learn.microsoft.com/en-us/azure/event-hubs/test-locally-with-event-hub-emulator) using
`Endpoint=sb://localhost;...;UseDevelopmentEmulator=true` and store checkpoints in
[Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite) via `UseDevelopmentStorage=true`
(see `AzureEventHubsConfiguration.cs`).

`Config.json` in this folder is mounted into the emulator and defines the `test-inbox-work` and `test-error` event hubs.

## Option 1: docker compose

From this folder:

```bash
docker compose up -d
docker compose down     # stop and remove when done
```

## Option 2: individual containers

The emulator reaches Azurite by container name, so both need to share a network:

```bash
docker network create development
docker run -d --name azurite --network development -p 10000:10000 -p 10001:10001 -p 10002:10002 mcr.microsoft.com/azure-storage/azurite:latest azurite --blobHost 0.0.0.0 --queueHost 0.0.0.0 --tableHost 0.0.0.0 --skipApiVersionCheck
```

Then run `eventhubs-emulator.cmd` (Windows), or the equivalent from this folder:

```bash
docker run -d --name eventhubs-emulator --network development -p 5672:5672 -p 19092:9092 -p 5300:5300 -v "$(pwd)/Config.json:/Eventhubs_Emulator/ConfigFiles/Config.json" -e BLOB_SERVER=azurite -e METADATA_SERVER=azurite -e ACCEPT_EULA=Y mcr.microsoft.com/azure-messaging/eventhubs-emulator:latest
```

Clean up:

```bash
docker rm -f eventhubs-emulator azurite
docker network rm development
```

## Checkpoint container

Create the `eh-shuttle-hopper` blob container in Azurite (for example using
[Azure Storage Explorer](https://azure.microsoft.com/en-us/products/storage/storage-explorer)) before running the fixtures.

> Port `5672` clashes with RabbitMQ; stop that container first. The emulator's Kafka endpoint is published on host port
> `19092` so that it does not clash with a Kafka broker on `9092`.
