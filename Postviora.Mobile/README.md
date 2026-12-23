# Postviora Mobile

Flutter Android client for Postviora's existing ASP.NET Core API. The web client and server-side scheduler remain unchanged.

## Run
Use Flutter stable 3.50.4 or compatible, Android SDK platform 36, and a full JDK 21. From this directory:

```sh
flutter pub get
flutter analyze
flutter test
flutter build apk --debug --dart-define=POSTVIORA_API_URL=https://postviora.flyasp.net
```

The API base URL defaults to the combined deployed site. The protected /api/auth/me route returned 401 without credentials; authenticated production operations have not been tested. Never put account passwords, Meta tokens, Google credentials or signing keys into source control.

## Workflows
- Animated asymmetric branding, login, secure session refresh and logout
- Dashboard reads live scheduler counts and execution status
- Queue search/filter, confirmed per-row manual trigger
- Composer: existing media, selected active accounts, draft/schedule/publish with confirmation
- Post history and target details, media browse/filter/paging and Drive scan
- Existing social account list, connect/test/edit and confirmed activation
- Scheduler interval and Google Sheets/Drive identifiers; service-account key can be supplied for testing and server-side saving; never persisted locally

Password recovery and arbitrary device file upload require backend support that is not present in the existing API. No database changes are included. Video assets are represented by their type and metadata; only image thumbnails from the same trusted API origin are loaded.

## Verification
The API tests use in-memory session storage and HTTP mocks. The widget tests exercise opening, inline validation and authentication failure without production data. An opt-in fixture-backed visual test captures all nine implemented screens: set POSTVIORA_PREVIEW_DIR to an output directory and POSTVIORA_FONT_DIR to the Flutter SDK material_fonts directory, then run flutter test test/preview_capture_test.dart. POSTVIORA_PREVIEW_WIDTH can select 360 or 390 dp. The visual capture test skips by default in the standard suite.

All publish, scheduling, token testing and account changes in real installations require the user's deliberate action. Do not test mutations against the live server.
