import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:postviora_mobile/core/api_client.dart';
import 'package:postviora_mobile/core/postviora_repository.dart';

class MemorySessionStore implements SessionStore {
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

http.Response ok(dynamic data) => http.Response(
    jsonEncode({'success': true, 'data': data, 'message': 'OK'}), 200,
    headers: {'content-type': 'application/json'});
http.Response unauthorized() => http.Response(
    jsonEncode({'success': false, 'message': 'Unauthorized', 'data': null}),
    401,
    headers: {'content-type': 'application/json'});
Json session(String token, String refresh) => {
      'accessToken': token,
      'refreshToken': refresh,
      'expiresAt': DateTime.now()
          .add(const Duration(hours: 1))
          .toUtc()
          .toIso8601String(),
      'user': {'name': 'Fixture', 'email': 'test@example.com'}
    };

void main() {
  test('rejects insecure and non-origin base URLs', () {
    expect(() => ApiClient(baseUrl: 'http://example.com'),
        throwsA(isA<ApiException>()));
    expect(() => ApiClient(baseUrl: 'https://example.com/api'),
        throwsA(isA<ApiException>()));
  });

  test(
      'login, bearer request, refresh after 401, and logout use exact API contract',
      () async {
    final store = MemorySessionStore();
    final paths = <String>[];
    final client = MockClient((request) async {
      paths.add(request.url.path);
      switch (request.url.path) {
        case '/api/auth/login':
          expect(request.method, 'POST');
          expect(request.headers['authorization'], isNull);
          expect(jsonDecode(request.body),
              {'email': 'test@example.com', 'password': 'fixture'});
          return ok(session('expired-access', 'refresh-1'));
        case '/api/scheduler/status':
          if (request.headers['authorization'] == 'Bearer expired-access') {
            return unauthorized();
          }
          expect(request.headers['authorization'], 'Bearer next-access');
          return ok({'isEnabled': false, 'pendingItems': 3});
        case '/api/auth/refresh':
          expect(jsonDecode(request.body), {'refreshToken': 'refresh-1'});
          return ok(session('next-access', 'refresh-2'));
        case '/api/auth/logout':
          expect(request.headers['authorization'], 'Bearer next-access');
          expect(jsonDecode(request.body), {'refreshToken': 'refresh-2'});
          return ok({'success': true});
      }
      fail('Unexpected request: ${request.url.path}');
    });
    final api = ApiClient(httpClient: client, sessionStore: store);
    await api.login('test@example.com', 'fixture');
    expect(api.session?.accessToken, 'expired-access');
    expect(store.value, contains('refresh-1'));
    final status = await PostvioraRepository(api).schedulerStatus();
    expect(status['pendingItems'], 3);
    expect(api.session?.refreshToken, 'refresh-2');
    await api.logout();
    expect(api.session, isNull);
    expect(store.value, isNull);
    expect(paths, [
      '/api/auth/login',
      '/api/scheduler/status',
      '/api/auth/refresh',
      '/api/scheduler/status',
      '/api/auth/logout'
    ]);
    api.dispose();
  });

  test('restore refuses a token stored for another host', () async {
    final store = MemorySessionStore()
      ..value = jsonEncode(
          {'host': 'https://other.example', 'session': session('x', 'y')});
    final api = ApiClient(
        sessionStore: store,
        httpClient: MockClient((_) async {
          fail('No network should occur.');
        }));
    await api.restore();
    expect(api.session, isNull);
    expect(store.value, isNull);
    api.dispose();
  });

  test('repo posts, queue, media and composer use existing endpoint fields',
      () async {
    final store = MemorySessionStore();
    final api = ApiClient(
        sessionStore: store,
        httpClient: MockClient((r) async {
          switch (r.url.path) {
            case '/api/auth/login':
              return ok(session('fixture-token', 'fixture-refresh'));
            case '/api/posts':
              if (r.method == 'POST') {
                final data = jsonDecode(r.body);
                expect(data['action'], 'schedule');
                expect(data['targetAccountIds'], ['account']);
                expect(data['mediaItemIds'], ['media']);
                expect(data['scheduledAt'], '2027-01-02T09:00:00.000Z');
                return ok({'id': 'post', 'status': 'scheduled'});
              }
              expect(r.url.queryParameters['status'], 'draft');
              return ok({'items': [], 'totalCount': 0});
            case '/api/media':
              expect(r.url.queryParameters['mediaType'], 'video');
              return ok({'items': [], 'totalCount': 0});
            case '/api/scheduler/queue':
              expect(r.url.queryParameters['statusFilter'], 'pending');
              return ok([
                {'rowIndex': 1, 'status': 'Pending'}
              ]);
          }
          fail('Unexpected route: ${r.url.path}');
        }));
    await api.login('test@example.com', 'fixture');
    final repo = PostvioraRepository(api);
    expect((await repo.posts(status: 'draft'))['totalCount'], 0);
    expect((await repo.media(type: 'video'))['totalCount'], 0);
    expect((await repo.queue(filter: 'pending')).single['rowIndex'], 1);
    expect(
        (await repo.createPost(
            caption: 'Fixture',
            mediaIds: ['media'],
            accountIds: ['account'],
            action: 'schedule',
            scheduledAt: DateTime.utc(2027, 1, 2, 9)))['status'],
        'scheduled');
    api.dispose();
  });
  test(
      'scheduler updates preserve stored credentials unless explicitly replaced',
      () async {
    final store = MemorySessionStore();
    final api = ApiClient(
        sessionStore: store,
        httpClient: MockClient((r) async {
          if (r.url.path == '/api/auth/login') {
            return ok(session('fixture-token', 'refresh'));
          }
          final body = jsonDecode(r.body) as Map;
          if (r.url.path == '/api/scheduler/settings') {
            expect(r.method, 'PUT');
            expect(body['intervalMinutes'], 5);
            expect(body.containsKey('googleServiceAccountJson'), isFalse);
            return ok({'isEnabled': false});
          }
          if (r.url.path == '/api/scheduler/trigger') {
            expect(body, {'rowIndex': 2});
            return ok({'success': true});
          }
          if (r.url.path == '/api/scheduler/test-google') {
            expect(body['googleServiceAccountJson'], 'fixture-json');
            return ok({'success': true});
          }
          fail('Unexpected route: ${r.url.path}');
        }));
    await api.login('test@example.com', 'fixture');
    final repo = PostvioraRepository(api);
    expect(
        (await repo.updateScheduler(
            enabled: false,
            interval: 5,
            spreadsheetId: 'sheet',
            sheetName: 'Sheet1',
            folderId: 'folder'))['isEnabled'],
        false);
    expect((await repo.trigger(rowIndex: 2))['success'], true);
    expect(
        (await repo.testGoogleConnection(
            credentials: 'fixture-json',
            spreadsheetId: 'sheet',
            sheetName: 'Sheet1',
            folderId: 'folder'))['success'],
        true);
    api.dispose();
  });
}
