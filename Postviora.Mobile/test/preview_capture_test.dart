import 'dart:ui' show ImageByteFormat;
import 'dart:convert';
import 'dart:io';
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:postviora_mobile/core/api_client.dart';
import 'package:postviora_mobile/main.dart';

class CaptureStore implements SessionStore {
  String? data;
  @override
  Future<String?> read() async => data;
  @override
  Future<void> write(String value) async {
    data = value;
  }

  @override
  Future<void> clear() async {
    data = null;
  }
}

http.Response envelope(dynamic data) => http.Response(
    jsonEncode({'success': true, 'data': data, 'message': 'Fixture'}), 200,
    headers: {'content-type': 'application/json'});

void main() {
  final directory = Platform.environment['POSTVIORA_PREVIEW_DIR'];
  testWidgets('capture actual fixture-backed mobile screens', (tester) async {
    if (directory == null) return;
    final fonts = Platform.environment['POSTVIORA_FONT_DIR']!;
    await tester.runAsync(() async {
      final roboto = FontLoader('Roboto');
      for (final file in [
        'Roboto-Regular.ttf',
        'Roboto-Medium.ttf',
        'Roboto-Bold.ttf'
      ]) {
        roboto.addFont(
            File('$fonts/$file').readAsBytes().then(ByteData.sublistView));
      }
      await roboto.load();
      for (final family in [
        'MaterialIcons',
        'packages/material_ui/MaterialIcons'
      ]) {
        final loader = FontLoader(family);
        loader.addFont(File('$fonts/MaterialIcons-Regular.otf')
            .readAsBytes()
            .then(ByteData.sublistView));
        await loader.load();
      }
      Directory(directory).createSync(recursive: true);
    });
    final store = CaptureStore();
    const mediaId = '11111111-1111-4111-8111-111111111111';
    final fixture = MockClient((r) async {
      switch (r.url.path) {
        case '/api/auth/login':
          return envelope({
            'accessToken': 'fixture',
            'refreshToken': 'fixture-refresh',
            'expiresAt':
                DateTime.now().add(const Duration(hours: 1)).toIso8601String(),
            'user': {'name': 'Demo workspace', 'email': 'demo@example.com'}
          });
        case '/api/scheduler/status':
          return envelope({
            'isEnabled': true,
            'intervalMinutes': 5,
            'pendingItems': 12,
            'publishedItems': 48,
            'duplicateItems': 2,
            'nextRunAt': '2026-12-24T09:45:00+05:30',
            'lastExecutionMessage':
                'Last scheduled post published successfully.',
            'googleSpreadsheetId': 'demo-sheet',
            'googleSheetName': 'Sheet1',
            'googleDriveFolderId': 'demo-folder',
            'isGoogleConfigured': true,
            'googleServiceAccountEmail': 'fixture@example.com'
          });
        case '/api/scheduler/queue':
          return envelope([
            {
              'rowIndex': 1,
              'imageName': 'Morning reel.mp4',
              'status': 'Pending',
              'fileExists': true,
              'caption': 'Morning update'
            },
            {
              'rowIndex': 2,
              'imageName': 'Product story.jpg',
              'status': 'Published',
              'fileExists': true
            }
          ]);
        case '/api/posts':
          return envelope({
            'items': [
              {'id': 'p1', 'caption': 'Morning update', 'status': 'published'},
              {'id': 'p2', 'caption': 'Product story', 'status': 'scheduled'}
            ],
            'hasNextPage': false
          });
        case '/api/media':
          return envelope({
            'items': [
              {
                'id': mediaId,
                'filename': 'Morning reel.mp4',
                'mimeType': 'video/mp4',
                'fileSizeFormatted': '12.4 MB'
              },
              {
                'id': '22222222-2222-4222-8222-222222222222',
                'filename': 'Product story.jpg',
                'mimeType': 'image/jpeg',
                'fileSizeFormatted': '1.8 MB'
              }
            ],
            'hasNextPage': false
          });
        case '/api/posts/accounts':
        case '/api/social-accounts':
          return envelope([
            {
              'id': 'account-fixture',
              'accountName': 'Demo Instagram',
              'username': 'demo',
              'platform': 'instagram',
              'isActive': true
            },
            {
              'id': 'account2-fixture',
              'accountName': 'Demo Facebook',
              'platform': 'facebook',
              'isActive': true
            }
          ]);
      }
      throw StateError('Unexpected fixture route: ${r.url.path}');
    });
    final api = ApiClient(httpClient: fixture, sessionStore: store);
    final key = GlobalKey();
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = Size(
        double.tryParse(
                Platform.environment['POSTVIORA_PREVIEW_WIDTH'] ?? '390') ??
            390,
        844);
    addTearDown(() {
      tester.view.resetPhysicalSize();
      tester.view.resetDevicePixelRatio();
    });
    await tester
        .pumpWidget(RepaintBoundary(key: key, child: PostvioraApp(api: api)));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    Future<void> save(String name) async {
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);
      await tester.runAsync(() async {
        final b =
            key.currentContext!.findRenderObject() as RenderRepaintBoundary;
        final img = await b.toImage(pixelRatio: 2);
        final bytes = await img.toByteData(format: ImageByteFormat.png);
        File('$directory/$name.png')
            .writeAsBytesSync(bytes!.buffer.asUint8List());
        img.dispose();
      });
    }

    await save('01-login');
    await tester.enterText(
        find.byType(TextFormField).first, 'demo@example.com');
    await tester.enterText(find.byType(TextFormField).last, 'fixture-password');
    await tester.ensureVisible(find.text('Sign in'));
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    await save('02-dashboard');
    await tester.tap(find.text('Queue').last);
    await save('03-queue');
    await tester.tap(find.byTooltip('Scheduler settings'));
    await save('04-scheduler');
    await tester.pageBack();
    await tester.pumpAndSettle();
    await tester.tap(find.text('Posts').last);
    await save('05-history');
    await tester.tap(find.text('Create post'));
    await save('06-composer');
    await tester.pageBack();
    await tester.pumpAndSettle();
    await tester.tap(find.text('Media').last);
    await save('07-media');
    await tester.tap(find.text('Settings').last);
    await save('08-settings');
    await tester.tap(find.text('Social accounts'));
    await save('09-accounts');
  }, skip: directory == null);
}
