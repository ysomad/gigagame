# Milestone 6 — Backend

Goal: accounts, server browser and unlocks; game servers admit only players the backend vouches for.

Status (2027-01-01): planned, not built. Built so far: `AccountService.CreateAccount`, `accounts` table, health.
Open decisions at the end.

## Parties and credentials

Three parties: the **client** (C#), the **game server** (C#, dedicated) and the **backend** (Go). Each link has its
own credential.

| Link | Credential | Lifetime | Checked by |
|---|---|---|---|
| Client → backend | **Session token**: 32 random bytes, stored hashed (`sessions`) | 30 days, sliding; revoked by logout | Backend, one DB lookup |
| Client → game server | **Match ticket**: signed by the backend | ~60 s, one use | Game server, offline, with the backend's public key |
| Game server → backend | **Server key**: issued to the host's account, secret in `local.cfg`, stored hashed | Until revoked | Backend |

- **Session token is opaque, not a JWT.** Only the backend reads it; a DB lookup is cheap at our traffic, and a ban
  or logout takes effect at once. A JWT would add key management for nothing.
- **Match ticket, not the session token, goes to the game server:**
  - The session token never reaches a game server: a rogue server or a sniffer can't take over an account.
  - The ticket names one `server_id`: it can't be replayed on another server.
  - ENet is unencrypted: a 60 s expiry and a one-use nonce make a sniffed ticket nearly worthless.
  - Checked offline: joining doesn't need the backend to be up.
  - A community server gets tickets only for itself: it learns a player's id and name, nothing it can use elsewhere.

## Server kinds

Every kind runs the same dedicated server process; the simulation and netcode don't differ.

- **Official:** ours. The `official` flag is set by us in the database, never by a request. The only kind whose
  `ReportMatch` is accepted: progress and unlocks come from official servers only, because a host controls their
  own server and could report anything.
- **Community:** anyone with an account. The host makes a server key from their account (`CreateServerKey`, with a
  session), puts it in `local.cfg`, the server registers and shows in the browser as community. No progress.
  Keys are revocable; a limit on servers per account.
- **Local (later, maybe):** a player hosts from the client for friends. The client starts the dedicated server as a
  child process (`--server`, config in `user://`), never a listen server inside the client. It registers with a
  short-lived server key the client gets from its own session, unlisted or listed; friends join from the browser or
  by address. Behaves as community. The host forwards the port; NAT punch-through and relays are out of scope.

Browser listing: the backend lists the address it sees the registration come from (not one the server claims), checks
the game port answers before listing, and drops a server after missed heartbeats.

## Match ticket

```proto
message MatchTicket {
  string account_id = 1;
  string server_id = 2;
  string player_name = 3;   // from the account, no longer typed by the client
  int64 expires_at_unix = 4;
  bytes nonce = 5;          // 16 bytes
  uint32 key_id = 6;        // signing key rotation
}
// on the wire: serialized ticket + signature
```

- ~100 bytes + signature: `Hello` still fits `PacketLimits.MaxPacketBytes`.
- `Hello` carries the ticket instead of the name: protocol version bump, round-trip tests updated.
- Game server on `Hello`:
  1. Check the signature (key by `key_id`).
  2. Check `server_id` is its own.
  3. Check it hasn't expired.
  4. Check the nonce isn't in a set of used ones, kept in memory until expiry.
  5. Allow one live connection per `account_id`.
  6. Take the player's name from the ticket.

  Once per join, not on the hot path.

## Services (`proto/backend/v1/`)

- `AccountService`: `CreateAccount`, `Login(email, password) → session_token`, `Logout`.
- `TicketService.IssueTicket(server_id) → ticket`: needs a session; bans are checked here.
- `ServerKeyService`, with a session: `CreateServerKey`, `RevokeServerKey`, for community hosts.
- `ServerBrowserService.ListServers`: public, or with a session.
- `GameServerService`, with the server key: `Register`, `Heartbeat`, `GetTicketKeys` (key id → public key, fetched
  on start), `ReportMatch(match_id, results)`.
  - `ReportMatch` is the only path that writes progress and unlocks; refused unless the server is official.
  - Idempotent by `match_id`, so the server can retry.

Auth goes in gRPC metadata, `authorization: Bearer …`: a C# client interceptor adds it, a connect interceptor in Go
reads it and puts `account_id` / `server_id` in the context for handlers.

## Flow

```
client ──Login──────────────▶ backend      → session_token (saved in user://, never the password)
client ──ListServers────────▶ backend
client ──IssueTicket(srv)───▶ backend      → signed ticket
client ──Hello(ticket)──────▶ game server  verified offline
server ──Register/Heartbeat─▶ backend      (server key)
server ──ReportMatch────────▶ backend      → unlocks
```

## Rules

- **TLS for the backend in production** (Caddy in front on the VPS); h2c only on localhost. Passwords never travel
  in plain text.
- **Dev mode:** no `backend_url` in `dev.cfg` → the server accepts `Hello` without a ticket, as now. Tests and smoke
  runs don't need the backend.
- **Backend calls in C# are async, off the game thread;** results are handed back to the main thread.

## Order

1. `sessions` migration → `Login` / `Logout` → auth interceptor (Go and C#).
2. `servers` migration → `GameServerService` (`Register`, `Heartbeat`, `GetTicketKeys`) → `ListServers`.
3. `IssueTicket` → `Hello` with ticket (protocol bump) → ticket check on the game server, tested.
4. `ReportMatch` and unlocks, once match results exist (milestone 5).
5. Community keys (`CreateServerKey`, `RevokeServerKey`), browser reachability check. Local hosting after, if wanted.

## Open decisions

1. **Ticket signature format:**
   - **Proto + ECDSA P-256 (leaning):** the C# class is already generated (`Game.Net.Backend`), `ECDsa` is built
     into .NET, `crypto/ecdsa` is in Go's standard library. No token library.
   - **JWT ES256:** a standard and easy to debug, but it needs a C# package and is bigger on the wire.
   - **PASETO v4.public (Ed25519):** the cleanest spec; check whether .NET has Ed25519 built in, else NSec or
     BouncyCastle.
