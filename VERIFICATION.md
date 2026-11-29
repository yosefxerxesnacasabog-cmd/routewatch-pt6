# RouteWatch PT6 verification record

Verified on Windows x64 on November 29, 2026 with .NET SDK 10.0.401.

## Build and automated tests

```powershell
dotnet build RouteWatch.sln -c Release --disable-build-servers -m:1
dotnet test RouteWatch.sln -c Release --no-build --no-restore -m:1
```

Release build succeeded with zero warnings and zero errors. xUnit reported **10 passed, 0 failed, 0 skipped**. Each published case uses fixture-backed fake HTTP responses and an independent file-backed SQLite database.

| Case | Result | Observation verified |
| --- | --- | --- |
| TC-01 | Pass | Requested the intended branch, persisted every shipment field with its UTC timestamp, and rejected mismatched response and shipment branches. |
| TC-02 | Pass | HTTP 503 with a valid empty body reported failure and preserved all existing rows. |
| TC-03 | Pass | Malformed JSON reported invalid data and preserved all existing rows. |
| TC-04 | Pass | A repeat kept the same database IDs, an update changed the stored row and inserted a new row, and absent rows survived the update and an empty response. |
| TC-05 | Pass | Both branches retained their own TRACK-01, and each branch's filter and summary used its own rows. |
| TC-06 | Pass | InTransit displayed only its matching row and left all summary counts intact. All restored both rows. |
| TC-07 | Pass | Parsed the exported filtered row, including its comma, quotes, newline, ordered header, and UTC timestamp. |
| TC-08 | Pass | A new service and database context recovered identical rows from the same SQLite file. |

The two additional passes were the starter's fake HTTP handler example and a regression test for upgrading a starter database with duplicate identities.

## Manual acceptance

| Case | Result | Method and observation |
| --- | --- | --- |
| MA-01 — Responsive external operations | Pass | Started the supplied HubLink service on port 5080 and used the ten-second delay for BR-001. The status showed the delayed refresh and Working, the refresh button was disabled, and the status dropdown opened during the request. The result reported five received, with totals of 5 saved, 1 pending, 2 in transit, 1 delivered, and 1 exception. Cleared the delay control, stopped the test service, and refreshed again. The app reported a refused connection and all five saved shipments remained visible. |
| MA-02 — Self-contained Windows x64 release | Pass on the available Windows x64 host | Published with `-c Release -r win-x64 --self-contained true` and opened the executable directly outside Visual Studio. Verified that it loaded the configured BR-001 and service address. Closed and reopened it with HubLink offline and observed all five saved records. The publish output includes the .NET 10.0.12 runtime, SQLite and graphics native libraries, configuration, and Avalonia theme and font assemblies. A separate Windows machine without an installed .NET runtime was unavailable for an additional check. |
