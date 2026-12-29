# Milestone 2 — Networked box (done 2026-12-25)

Headless server and 2 clients moving boxes at 128 Hz with prediction, reconciliation and interpolation,
at 100 ms ping and 2% loss in tests and live.

```
Client: read input -> ClientSession.Tick -> predict own player -> send inputs
                       ^ snapshots                                  | inputs (unreliable)
Server: ServerSession.Tick -> one input per player -> Step -> every 2nd tick: snapshot
```

How it works (still true):
- `FixedTickLoop`: accumulator, frame delta in, ticks out, catch-up cap; both roles use it.
- `BitWriter`/`BitReader` (`ref struct` over `Span<byte>`) + `Quantization`; overflow reported, not thrown.
- Input packets carry the last 4 inputs, so one lost packet loses nothing. Full snapshots, no deltas yet.
- Server: input ring buffer per client; a missing input repeats the last; too old, too far ahead or out of
  range is dropped (one `Why…()`). No `WorldState` class: `ServerSession` keeps the player array.
- `LaggedTransport` (shared by tests and live runs) delays both directions, so wrapping only the client
  gives the full ping.
- Clock sync (`Client/ClockSync`): each snapshot reports the client's input slack. The client nudges its
  time scale by 5% to keep 4 ticks and jumps when 16 or more off; the first report always jumps.
- Both sides snap state to snapshot precision every tick (`StateQuantization`), so a correction replays
  from the server's exact numbers.
- Others drawn about 3 snapshot intervals in the past. Joining costs a few corrections (8 in tests, 2 live),
  0 after.

Live baseline (debug, one Mac, 2 headless clients, 100 ms / 5 ms jitter / 2% loss): input slack 3 to 4
ticks; server 65 to 245 µs per tick with 2 players (budget 7800 µs), ~67 µs idle (ENet `Service`, interop).

Open: delta snapshots once state grows; 4-input redundancy and 3-interval delay are tunable guesses.
