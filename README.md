# RouteWatch | ITSD81 Performance Task 6

**Section** — BSIT3C

**Pair members**

- Yosef Xerxes S. Nacasabog — 2024300141
- Jazz Dwight W. Salac — 2024302318

RouteWatch retrieves shipments from HubLink, stores them in SQLite, and displays and exports records for the selected branch.

## Build and test

Use the .NET 10 SDK on Windows x64. From the solution directory:

```powershell
dotnet restore RouteWatch.sln
dotnet build RouteWatch.sln --no-restore
dotnet test RouteWatch.sln --no-build
dotnet run --project RouteWatch.Desktop
```

TC-01 through TC-08 use fake HTTP responses and individual temporary SQLite databases. See [VERIFICATION.md](VERIFICATION.md) for results.

## Configure and use

- Edit `appsettings.json` next to the executable to set `ApiBaseAddress` and `DefaultBranch`. You can also edit the service address and branch for the current session in the window.
- For the supplied local HubLink service, start `HubLink-Local-Server\Start-HubLink.cmd` from the original student package. Use `http://127.0.0.1:5080` and `BR-001`. The alternate launcher uses port 5081. Use the instructor's URL if HubLink is hosted elsewhere.
- Select **Refresh from service** to add or update records by branch and tracking number. **Load saved** reads locally stored data without contacting HubLink. The status filter changes the rows displayed, and **Export CSV** saves those rows.
- The database is stored at `%LOCALAPPDATA%\RouteWatch-Student\shipments.db`. When opening a starter database with duplicate identities, RouteWatch keeps the latest UTC record for each identity. Timestamp ties keep the row with the highest database ID.

## Publish and launch on Windows x64

```powershell
dotnet publish .\RouteWatch.Desktop\RouteWatch.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

Keep the entire published directory together. Run `RouteWatch.Desktop.exe` from that directory. The package includes its .NET runtime. Start HubLink separately to refresh shipments.

## Acknowledgment

ChatGPT assisted with implementing the xUnit suite, diagnosing and repairing defects, and preparing release and verification documentation.
