# Balance tests: report, never adjust

Owner rule (2026-12-04): every test in this project is a balance test. A failure is a finding for the owner, never a task to
make green.

- Do **not** change content (quest targets or days, reward amounts, prices, curves, weights, stamina costs, unlock levels).
- Do **not** widen, loosen or move a band, threshold or expectation.
- Do **not** change the sim player's behaviour so a target becomes reachable.
- Do: report the failing test, the actual vs expected numbers, the cause and the options, then wait for the owner's explicit
  decision. A red balance test blocks pushing and releasing until then.

Full rule: `docs/agent-workflow.md`, section "Balance tests".
