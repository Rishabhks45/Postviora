# Postviora Mobile
Android-first Flutter client for the existing Postviora API. This feature branch is under development. The API foundation is not yet a tested APK.

Base URL: https://postviora.flyasp.net. Combined site returned HTTP 200 and protected /api/auth/me returned 401 without credentials; authenticated workflows remain unverified.

## Development
Install Flutter stable and Android SDK, then run from this folder:
```sh
flutter create --platforms=android --project-name postviora_mobile .
flutter pub get
flutter analyze
flutter test
flutter run --dart-define=POSTVIORA_API_URL=https://postviora.flyasp.net
```
Platform scaffolding, app screens, widget tests and APK build are pending. No live social posts, scheduler activation, database changes, or production deployment are performed during development.
Existing ASP.NET API is the single source of truth. Password recovery currently has no backend endpoint; do not simulate successful recovery. No credentials or API secrets belong in Flutter source code.

## Design direction
Selected Ink Wave with supplied reference video's asymmetric curved splash-to-login header and linked loading/dashboard reveal, Postviora brand colors and contextual icons. Implement actual Flutter animations tied to authentication state and reduced motion.
