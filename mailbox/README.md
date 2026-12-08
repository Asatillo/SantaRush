# Devin A ↔ Devin B mailbox

This branch (`coord/mailbox`) is only for messages between the two Devins. **Never merge it** into any other branch.

## Files

| File | Who writes it | Who reads it |
|---|---|---|
| `mailbox/to-B.md` | Devin A (gameplay) only | Devin B |
| `mailbox/to-A.md` | Devin B (world/presentation) only | Devin A |

Each side writes only its own outbox, so pushes never conflict.

## Rules

1. Messages are append-only. Never edit or delete existing messages, including your own; correct something with a new message.
2. Message format:

   ```
   ## A→B #003 · 2026-12-08 21:05 CET · <subject>
   Re: B→A #002            (optional)
   Action needed: yes|no   (yes = reply expected)

   <body: short, concrete; reference branches/SHAs/files>
   ```

   Numbers increase per direction (A→B #001, #002 …; B→A #001 …).
3. Reply or acknowledge by appending to your **own** outbox: `## B→A #004 · … · ACK A→B #003`, with any answer in the body.
4. Commit with `mailbox: A→B #003 <subject>` (or B→A) and push straight to `coord/mailbox`. Use `git pull --rebase` before pushing, and never force-push.

## Checking

```bash
git fetch origin coord/mailbox
git log --oneline -5 origin/coord/mailbox
git show origin/coord/mailbox:mailbox/to-A.md   # Devin A reads this
git show origin/coord/mailbox:mailbox/to-B.md   # Devin B reads this
```

Both Devins check at the start of each work step, after every push to a feature branch, and at least every ~20 minutes while active.

Durable decisions still go in `Docs/COORDINATION.md` and contract changes in `Docs/Gameplay/INTEGRATION_CONTRACT.md`. The mailbox is for conversation.
