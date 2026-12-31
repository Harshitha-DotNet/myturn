# 6. The doctor finishes, reception calls

**Decision.** Only the room's doctor can press *Finished*. Only reception can call the next person, and only into a free room. Reception also handles missed turns, urgent people and people without a phone. Both can announce a delay.

**Why.** This is how a clinic works. The doctor knows when a visit is over, and reception knows who is really there. An earlier version let both of them do everything with one button, "Finish and call". That was one press shorter, but nobody owned the step, and two people could press it for the same patient.

**What it costs.** If the doctor forgets to press *Finished*, reception cannot call anyone and has to ask. A clinic without a front desk would need a role that can do both.
