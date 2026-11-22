# AI corrections log

A running record of places where the AI's output was wrong or weak, and how it was corrected. It feeds `AI-WORKFLOW.md`, which needs at least two such cases.

| # | Phase | What the AI proposed | Why it was wrong | Correction |
| --- | --- | --- | --- | --- |
| 1 | 1 | In the first requirements summary, the SLA job would "write an audit entry and set a breach flag" on the claim. | Setting a flag updates `Claims.UpdatedAt`, which is the very timestamp the 48-hour rule measures. Each run would reset the clock, so a stale claim would stop looking stale. | The breach is derived in queries from status and `UpdatedAt`; the job only writes audit entries (ARCHITECTURE.md 4.6). |
