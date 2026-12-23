import 'dart:convert';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:postviora_mobile/core/api_client.dart';
import 'package:postviora_mobile/main.dart';

class FixtureStore implements SessionStore {
  String? value;
  @override
  Future<String?> read() async => value;
  @override
  Future<void> write(String newValue) async {
    value = newValue;
  }

  @override
  Future<void> clear() async {
    value = null;
  }
}

void main() {
  testWidgets(
      'login animation opens to a working form; invalid login does not call API',
      (tester) async {
    final fixture = MockClient((_) async {
      fail('No HTTP call expected.');
    });
    final api = ApiClient(sessionStore: FixtureStore(), httpClient: fixture);
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = const Size(390, 844);
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });
    await tester.pumpWidget(PostvioraApp(api: api));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    expect(find.text('Welcome back'), findsOneWidget);
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(find.text('Enter a valid email address.'), findsOneWidget);
  });
  testWidgets('auth failure returns button and retains inline error',
      (tester) async {
    final fixture = MockClient((r) async {
      expect(r.url.path, '/api/auth/login');
      return http.Response(
          jsonEncode({
            'success': false,
            'message': 'Invalid credentials',
            'data': null
          }),
          401,
          headers: {'content-type': 'application/json'});
    });
    final api = ApiClient(sessionStore: FixtureStore(), httpClient: fixture);
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = const Size(390, 844);
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });
    await tester.pumpWidget(PostvioraApp(api: api));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    await tester.enterText(
        find.byType(TextFormField).first, 'test@example.com');
    await tester.enterText(find.byType(TextFormField).last, 'invalid');
    await tester.ensureVisible(find.text('Sign in'));
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(find.text('Invalid credentials'), findsOneWidget);
    expect(find.text('Sign in'), findsOneWidget);
  });
}
