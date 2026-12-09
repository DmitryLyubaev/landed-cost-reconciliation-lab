# Verification

Tested implementation commit `c0d62443b385d596389d968c90523d53d17dd330` on Windows with .NET SDK 10.0.201 and local SQL Server 2022 Express 16.0.1220.3.

| Check | Result |
| --- | --- |
| Three xUnit allocation tests | Passed. The tests verify converted values, exact charge totals, a stable rounding tie and invalid exchange rates. |
| Four xUnit SQL Server integration tests | Passed. A first import creates one receipt and three valuation rows. Identical and concurrent replays add zero rows. Changed input with the same receipt ID is rejected. Missing FX leaves both tables empty. |
| CLI replay | Passed. It returned `ALREADY IMPORTED` and generated a CSV identical to the [committed report](reconciliation.csv). SQL Server returned one receipt and three lines, valued at 27,903 AUD cents. |
| CLI missing-rate fixture | Passed. It returned exit code 2 with a clear exchange-rate message and produced no report. The demo valuation remained at 27,903 AUD cents. |

Seven tests passed. The [walkthrough](../README.md#two-minute-walkthrough) includes the reproduction commands.

## CV bullet

- Built a .NET and SQL Server landed-cost reconciliation CLI that allocated AUD freight and customs charges across a EUR supplier receipt, tied the report to the cent, and verified that repeat imports left inventory valuation unchanged.
