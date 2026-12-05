# Local Kafka for the fixtures

The fixtures connect to a single Kafka broker (KRaft mode, no ZooKeeper) at `localhost:9092` (see `KafkaConfiguration.cs`).

## Option 1: docker compose

From this folder:

```bash
docker compose up -d
docker compose down     # stop and remove when done
```

## Option 2: individual container

```bash
docker run -d --name broker --hostname broker -p 9092:9092 -e KAFKA_BROKER_ID=1 -e KAFKA_LISTENER_SECURITY_PROTOCOL_MAP=PLAINTEXT:PLAINTEXT,PLAINTEXT_HOST:PLAINTEXT,CONTROLLER:PLAINTEXT -e KAFKA_ADVERTISED_LISTENERS=PLAINTEXT://broker:29092,PLAINTEXT_HOST://localhost:9092 -e KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR=1 -e KAFKA_GROUP_INITIAL_REBALANCE_DELAY_MS=0 -e KAFKA_TRANSACTION_STATE_LOG_MIN_ISR=1 -e KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR=1 -e KAFKA_PROCESS_ROLES=broker,controller -e KAFKA_NODE_ID=1 -e KAFKA_CONTROLLER_QUORUM_VOTERS=1@broker:29093 -e KAFKA_LISTENERS=PLAINTEXT://broker:29092,CONTROLLER://broker:29093,PLAINTEXT_HOST://0.0.0.0:9092 -e KAFKA_INTER_BROKER_LISTENER_NAME=PLAINTEXT -e KAFKA_CONTROLLER_LISTENER_NAMES=CONTROLLER -e KAFKA_LOG_DIRS=/tmp/kraft-combined-logs -e CLUSTER_ID=MkU3OEVBNTcwNTJENDM2Qk apache/kafka:latest
```

Clean up:

```bash
docker rm -f broker
```

> The Azure Event Hubs emulator publishes its Kafka endpoint on host port `19092`, so both can run at the same time.
