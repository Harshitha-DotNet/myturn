# 3. Send the whole board to everyone

**Decision.** After each change, all phones receive the same small message: who is in the room, who waits, and the wait for each. Each phone finds its own number. The message carries a version number.

**Why.** One message for everyone means no database work per phone. A complete board also repairs itself: a phone that missed three messages is right after the fourth. The version lets a phone ignore a message that arrives late.

**What it costs.** Everyone can see all the numbers, so the board must never contain a name or say who is urgent. A test checks that. The message grows with the queue, which is fine for dozens of people.
