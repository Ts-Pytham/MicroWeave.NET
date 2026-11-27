# MicroWeave.Messaging.MassTransit

The MicroWeave messaging adapter configures RabbitMQ and the MassTransit Entity Framework Core Outbox and Inbox with PostgreSQL locking. It targets .NET 10. Register the adapter in a service's composition root and include the Outbox and Inbox mappings in its own `DbContext` and migrations.

This package targets the Apache-2.0 MassTransit `8.5.12` baseline. Massient ends upstream support for MassTransit 8 on December 31, 2026. MassTransit 9 and later have separate licensing terms. Review support and migration options before deployment. [Massient FAQ](https://massient.com/) · [MicroWeave messaging guide](https://github.com/Ts-Pytham/MicroWave.NET/blob/main/samples/README.md#messaging)
