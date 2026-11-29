# Local RabbitMQ for the fixtures

The fixtures connect to `127.0.0.1:5672` using the default `guest`/`guest` credentials (see `RabbitMQConfiguration.cs`).

## Option 1: docker compose

From this folder:

```bash
docker compose up -d
docker compose down     # stop and remove when done
```

## Option 2: individual container

```bash
docker run -d --name shuttle-hopper-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:4-management
```

The management UI is available at <http://localhost:15672>.

Clean up:

```bash
docker rm -f shuttle-hopper-rabbitmq
```

> Port `5672` is also used by the Azure Event Hubs emulator; only run one of them at a time.
