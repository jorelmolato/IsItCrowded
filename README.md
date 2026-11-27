# Is It Crowded? Nuvali

A local MVP for exploring Nuvali, checking typical venue busyness, contributing reports, and building a simple itinerary. It does **not** measure area density or live headcounts.

## Backend architecture

The backend uses four projects with dependencies pointing inward:

- `server\Domain`: place, forecast, and report models.
- `server\Application`: use cases and interfaces for place, forecast, and report data.
- `server\Infrastructure`: Google Places and BestTime integrations, demo data, and the SQLite report repository.
- `server` (API): HTTP validation, endpoints, middleware, and dependency injection.

The API references Application and Infrastructure; Infrastructure implements Application interfaces and references Application; Application references Domain. The existing database and API endpoints remain unchanged.

## Run locally

Requires .NET SDK 10 and Node.js 20.19+ or 22.12+.

In one PowerShell terminal:

```powershell
cd D:\source\IsItCrowded\server
dotnet run --launch-profile http
```

In another:

```powershell
cd D:\source\IsItCrowded\web
npm install
npm run dev
```

Open the address printed by Vite. Its development proxy forwards `/api` requests to `http://localhost:5031`. Without keys, example locations and synthetic forecasts are labeled **Demo**. Submitted reports are stored in `server\crowds.db` and are not demo data. The SQLite database is local to the API machine.

## Live data

Set environment variables in the same terminal before starting the API:

```powershell
$env:GooglePlaces__ApiKey = 'YOUR_GOOGLE_PLACES_KEY'
$env:BestTime__PublicKey = 'YOUR_BESTTIME_PUBLIC_KEY'
$env:BestTime__Venues__GOOGLE_PLACE_ID = 'BESTTIME_VENUE_ID'
dotnet run --launch-profile http
```

Replace `GOOGLE_PLACE_ID` in the environment variable name with the actual Google place ID. Add one variable per manually verified venue. In PowerShell, if a place ID contains characters unsuitable for variable syntax, use `[Environment]::SetEnvironmentVariable('BestTime__Venues__THE_PLACE_ID', 'BESTTIME_VENUE_ID', 'Process')` instead. Do not commit keys. Enable Places API (New), configure billing, and restrict the Google server key. Search uses Google's Text Search and may return places outside Nuvali; it does not define an official Nuvali boundary.

Create BestTime forecasts separately through BestTime, verify each venue's name and address, and map the returned ID to the matching Google place ID. The public key must belong to the same BestTime key pair that created the forecast. This app queries existing weekly forecasts; it never creates forecasts. Each mapped result triggers a BestTime query when loaded or the date changes, which may incur charges. Without a verified mapping, that place's forecast is unavailable. When Google is not configured, BestTime mappings may also be set for the example IDs (such as `demo-solenad`); those must still be verified independently.

Provider errors are shown rather than replaced by demo results. Forecast percentages describe each venue relative to its own peak, not occupancy. BestTime's 6 AM–5 AM day window is converted to Manila calendar days. Reports show the last two hours and are unverified. A quiet-time suggestion is not an opening-hours guarantee. The itinerary is an illustrative 90-minute-per-stop list, not route optimization; verify travel, opening hours and bookings.

Before deploying, review [Google Places policies](https://developers.google.com/maps/documentation/places/web-service/policies), including attribution, caching, derived-use and permitted map display, and BestTime's terms for your use. Check billing and coverage for your chosen venues.

## Prototype limitations

Reports are anonymous and have only a basic shared rate limit; they can be manipulated. There is no authentication, moderation, automated data retention, or verified location. Do not expose this prototype publicly without adding appropriate abuse prevention, privacy/retention policies, monitoring, HTTPS, and production deployment controls. Itinerary state is kept only in the browser until refresh. The demo is not evidence that these venues are currently open or available.

## Verification

```powershell
cd D:\source\IsItCrowded\server
dotnet build
dotnet run --project ..\tests\ForecastParser.Tests.csproj
cd D:\source\IsItCrowded\web
npm run build
npm run lint
```
