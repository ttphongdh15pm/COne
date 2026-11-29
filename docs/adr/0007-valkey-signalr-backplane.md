# ADR-0007: Valkey as the SignalR backplane, one replica forwards Worker signals

- **Status:** Accepted
- **Date:** 2026-11-30
- **Ticket:** CT-080 (part 3)

## Context

TS-11.1 asks for a Redis backplane when more than one `api` replica runs, and TS-3 listed the `redis:7` image for it. Without a
backplane, a hub message only reaches the clients connected to the replica that sends it. Since Redis 7.4 the Redis server is no
longer under a BSD licence (RSAL/SSPL, AGPL from Redis 8), and the `redis:7` tag stops at 7.2 for the BSD code.

Worker signals (feed changes and new notification ids, CT-031 and CT-080) reach the Api through PostgreSQL `NOTIFY`, which every
replica hears. With a backplane each replica would broadcast the same signal to every client, once per replica.

## Options

| Option | Pros | Cons |
| --- | --- | --- |
| **Valkey (Linux Foundation fork of Redis 7.2, BSD)** | Same protocol, works with `Microsoft.AspNetCore.SignalR.StackExchangeRedis`; open source; small | One more container |
| Redis 8 | The original | AGPL; licence changes in the past |
| PostgreSQL `NOTIFY` as the backplane | No new container | No supported SignalR backplane exists; we would write and maintain one |

For Worker signals: (a) one replica forwards them, elected with a PostgreSQL advisory lock, or (b) every replica forwards and
clients drop duplicates. (b) puts the work in every client and still sends N copies.

## Decision

- The `cache` service runs **Valkey 8.1** without persistence, on the internal `backend` network, with a generated password
  (`deploy/secrets/cache_password`). It is always part of the stack, so scaling is only `--scale api=N`.
- The Api adds the StackExchange.Redis backplane when `Realtime:Redis` is set (channel prefix `cone`); empty = in-memory hub, as
  in tests and `dotnet run`. `abortConnect=false`: the Api starts and reconnects when Valkey is down.
- With the backplane on, only the replica holding the advisory lock `0x434F6E650001` on its listening connection forwards Worker
  signals. Others retry every 5 seconds, so a new leader takes over within about 5 seconds after the old one stops; signals in
  that gap are lost (feeds refresh on the next event; notifications stay in the list).
- Hub clients connect with WebSockets and skip the negotiate request, so a connection never depends on two requests reaching the
  same replica (no sticky sessions needed for the `api`).

## Consequences

- TS-3 and TS-11 updated: `cache` (Valkey) instead of `redis:7`.
- The desktop client (CT-014) must also use WebSockets with `SkipNegotiation`.
- If Valkey is down, no client gets live messages (the Redis backplane delivers local messages through it too) until it is back. Saves never fail because of it: realtime sends are best effort and notifications stay in the person's list.
