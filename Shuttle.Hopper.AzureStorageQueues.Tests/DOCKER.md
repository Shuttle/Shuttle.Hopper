# Local Azure Storage (Azurite) for the fixtures

The fixtures use the `UseDevelopmentStorage=true` connection string (see `AzureStorageQueueConfiguration.cs`), which
targets the [Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite) emulator on the default
ports `10000`-`10002`.

## Option 1: docker compose

From this folder:

```bash
docker compose up -d
docker compose down     # stop and remove when done
```

## Option 2: individual container

```bash
docker run -d --name azurite -p 10000:10000 -p 10001:10001 -p 10002:10002 mcr.microsoft.com/azure-storage/azurite:latest azurite --blobHost 0.0.0.0 --queueHost 0.0.0.0 --tableHost 0.0.0.0 --skipApiVersionCheck
```

Clean up:

```bash
docker rm -f azurite
```

> The Azure Event Hubs fixtures also use an `azurite` container; a single running instance serves both.
