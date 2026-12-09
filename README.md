# Landed Cost Reconciliation Lab

A .NET 10 CLI for a synthetic wholesaler receipt. It converts a EUR supplier invoice to AUD, allocates freight and customs to three stock lines, and exports a reconciliation CSV from the settled SQL Server rows.

## Run locally

Use Windows with the .NET 10 SDK and a running local SQL Server Express instance named `SQLEXPRESS`. The CLI uses shared memory and Windows authentication. The current Windows account needs permission to create the demo database and the temporary databases used by the integration tests.

```powershell
dotnet restore tests/LandedCost.Tests/LandedCost.Tests.csproj --locked-mode
dotnet run --project src/LandedCost.Cli --configuration Release --no-restore -- init
dotnet run --project src/LandedCost.Cli --configuration Release --no-build -- import fixtures/receipt.json reconciliation.csv
Get-Content reconciliation.csv
```

The first import into an empty `LandedCostLab` database reports `IMPORTED`. Run the same command again and it reports `ALREADY IMPORTED` and exports the same report. The receipt and its inventory valuation rows commit in one transaction. A repeated receipt ID with changed input is rejected.

## Two-minute walkthrough

After the setup above, make a temporary copy of the fixture with a fresh receipt ID. Run both imports with that copy. The first prints `IMPORTED` and the second prints `ALREADY IMPORTED`. Each walkthrough run adds one synthetic receipt to the demo database.

```powershell
$receipt = Get-Content -Raw -LiteralPath 'fixtures/receipt.json' | ConvertFrom-Json
$receipt.receiptId = 'RCPT-' + [guid]::NewGuid().ToString('N').ToUpperInvariant()
$demoReceipt = Join-Path ([System.IO.Path]::GetTempPath()) "$($receipt.receiptId).json"
$receipt | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $demoReceipt -Encoding utf8
dotnet run --project src/LandedCost.Cli --configuration Release --no-build -- import $demoReceipt reconciliation.csv
dotnet run --project src/LandedCost.Cli --configuration Release --no-build -- import $demoReceipt reconciliation.csv
Get-Content reconciliation.csv
Remove-Item -LiteralPath $demoReceipt
```

| Time | Show |
| --- | --- |
| 0:00-0:25 | Open the [receipt fixture](fixtures/receipt.json). The EUR line totals are €40.00, €40.00 and €80.00. The supplied rate is A$1.65 per euro. |
| 0:25-0:55 | Import the temporary receipt with its fresh ID and show `IMPORTED`. Open the generated CSV. The converted line values are A$66.00, A$66.00 and A$132.00, so the weights are 1:1:2. |
| 0:55-1:25 | Compare each charge column with the fixture. Freight adds to A$10.01, customs adds to A$5.02, and the landed total is A$279.03. The two A$66.00 lines tie for the leftover customs cent. Line 1 receives it. |
| 1:25-2:00 | Repeat the import using the same temporary receipt and show `ALREADY IMPORTED`. Run the missing-rate fixture and show the error. The SQL integration tests verify the replay leaves the ledger unchanged and the missing-rate receipt writes zero rows. |

Run the missing-rate case and the tests from the checkout:

```powershell
dotnet run --project src/LandedCost.Cli --configuration Release --no-build -- import fixtures/missing-rate.json missing-rate.csv
dotnet test tests/LandedCost.Tests/LandedCost.Tests.csproj --configuration Release --no-restore
```

The missing-rate command exits with code 2. The tests use individually named temporary SQL Server databases.

## Operations reconciliation

Convert the EUR value of each full line to AUD cents, rounding half cents away from zero. Allocate each charge independently. Round each proportional share down to whole cents, then give its remaining cents to the largest fractional shares. Break ties by ascending line number.

| Line | Purchase EUR | Purchase AUD | Freight AUD | Customs AUD | Landed AUD |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 40.00 | 66.00 | 2.50 | 1.26 | 69.76 |
| 2 | 40.00 | 66.00 | 2.50 | 1.25 | 69.75 |
| 3 | 80.00 | 132.00 | 5.01 | 2.51 | 139.52 |
| **Total** | **160.00** | **264.00** | **10.01** | **5.02** | **279.03** |

[Test results and CV bullet](docs/verification.md)
