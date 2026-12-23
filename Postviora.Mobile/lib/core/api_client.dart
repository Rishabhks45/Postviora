import 'dart:async';
import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/http.dart' as http;

typedef Json = Map<String, dynamic>;
const defaultApiUrl = String.fromEnvironment('POSTVIORA_API_URL',
    defaultValue: 'https://postviora.flyasp.net');

class ApiException implements Exception {
  const ApiException(this.message, {this.status = 0});
  final String message;
  final int status;
  @override
  String toString() => message;
}

abstract interface class SessionStore {
  Future<String?> read();
  Future<void> write(String value);
  Future<void> clear();
}

class SecureSessionStore implements SessionStore {
  SecureSessionStore([FlutterSecureStorage? storage])
      : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;
  static const _key = 'postviora.session.v1';
  @override
  Future<String?> read() => _storage.read(key: _key);
  @override
  Future<void> write(String value) => _storage.write(key: _key, value: value);
  @override
  Future<void> clear() => _storage.delete(key: _key);
}

class AuthSession {
  const AuthSession(
      this.accessToken, this.refreshToken, this.expiresAt, this.user);
  final String accessToken;
  final String? refreshToken;
  final DateTime expiresAt;
  final Json user;
  factory AuthSession.fromJson(Json data) {
    final access = data['accessToken'];
    final expiry = DateTime.tryParse(data['expiresAt']?.toString() ?? '');
    if (access is! String || access.isEmpty || expiry == null) {
      throw const ApiException('Invalid authentication response.');
    }
    return AuthSession(access, data['refreshToken'] as String?, expiry,
        Map<String, dynamic>.from(data['user'] as Map? ?? {}));
  }
  Json toJson() => {
        'accessToken': accessToken,
        'refreshToken': refreshToken,
        'expiresAt': expiresAt.toIso8601String(),
        'user': user,
      };
}

/// Existing backend contract. No provider secrets are embedded in the client.
class ApiClient extends ChangeNotifier {
  ApiClient(
      {String baseUrl = defaultApiUrl,
      http.Client? httpClient,
      SessionStore? sessionStore})
      : baseUri = _validateBase(baseUrl),
        _http = httpClient ?? http.Client(),
        _store = sessionStore ?? SecureSessionStore();
  final Uri baseUri;
  final http.Client _http;
  final SessionStore _store;
  AuthSession? _session;
  Future<void>? _refreshing;
  int _generation = 0;
  AuthSession? get session => _session;

  static Uri _validateBase(String value) {
    final uri = Uri.tryParse(value.trim());
    if (uri == null ||
        uri.scheme != 'https' ||
        uri.host.isEmpty ||
        uri.userInfo.isNotEmpty ||
        uri.hasQuery ||
        uri.hasFragment ||
        (uri.path.isNotEmpty && uri.path != '/')) {
      throw const ApiException('Enter a valid HTTPS API host.');
    }
    return uri.replace(path: '/');
  }

  Future<void> restore() async {
    final raw = await _store.read();
    if (raw == null) return;
    try {
      final stored = jsonDecode(raw) as Json;
      if (stored['host'] != baseUri.origin) {
        await _store.clear();
        return;
      }
      _session = AuthSession.fromJson(stored['session'] as Json);
      if (_session!.expiresAt.isBefore(DateTime.now())) {
        await _refresh();
      } else {
        notifyListeners();
      }
    } catch (_) {
      await _clear();
    }
  }

  Future<void> _accept(Json data, int generation) async {
    if (generation != _generation) {
      throw const ApiException('Session changed. Try again.');
    }
    final next = AuthSession.fromJson(data);
    await _store
        .write(jsonEncode({'host': baseUri.origin, 'session': next.toJson()}));
    if (generation != _generation) {
      await _store.clear();
      throw const ApiException('Session changed. Try again.');
    }
    _session = next;
    notifyListeners();
  }

  Future<void> login(String email, String password) async {
    final gen = ++_generation;
    final data = await _send('POST', '/api/auth/login',
        body: {'email': email.trim(), 'password': password},
        authenticated: false);
    await _accept(data as Json, gen);
  }

  Future<void> _clear() async {
    ++_generation;
    _session = null;
    try {
      await _store.clear();
    } finally {
      notifyListeners();
    }
  }

  Future<void> logout() async {
    final token = _session?.refreshToken;
    try {
      if (_session != null) {
        await _send('POST', '/api/auth/logout',
            body: {'refreshToken': token}, retry: false);
      }
    } finally {
      await _clear();
    }
  }

  Future<void> _refresh() {
    final current = _refreshing;
    if (current != null) return current;
    final future = _refreshSession();
    _refreshing = future;
    return future.whenComplete(() {
      if (identical(_refreshing, future)) _refreshing = null;
    });
  }

  Future<void> _refreshSession() async {
    final token = _session?.refreshToken;
    final gen = _generation;
    if (token == null || token.isEmpty) {
      await _clear();
      throw const ApiException('Session expired. Please sign in.', status: 401);
    }
    try {
      final result = await _send('POST', '/api/auth/refresh',
          body: {'refreshToken': token}, authenticated: false);
      await _accept(result as Json, gen);
    } on ApiException catch (e) {
      if (e.status == 401 && gen == _generation) await _clear();
      rethrow;
    }
  }

  Future<dynamic> get(String path, {Map<String, String>? query}) =>
      _send('GET', path, query: query);
  Future<dynamic> post(String path, Json body) =>
      _send('POST', path, body: body);
  Future<dynamic> put(String path, Json body) => _send('PUT', path, body: body);
  Future<dynamic> patch(String path) => _send('PATCH', path);
  Future<dynamic> delete(String path) => _send('DELETE', path);

  Future<dynamic> _send(String method, String path,
      {Json? body,
      Map<String, String>? query,
      bool authenticated = true,
      bool retry = true}) async {
    if (!path.startsWith('/api/') || path.contains('://')) {
      throw const ApiException('Invalid API path.');
    }
    if (authenticated && _session == null) {
      throw const ApiException('Please sign in.', status: 401);
    }
    if (authenticated &&
        retry &&
        _session!.expiresAt
            .isBefore(DateTime.now().add(const Duration(seconds: 30)))) {
      await _refresh();
    }
    final token = authenticated ? _session?.accessToken : null;
    final request = http.Request(
        method, baseUri.resolve(path).replace(queryParameters: query));
    request.followRedirects = false;
    request.headers['Accept'] = 'application/json';
    if (token != null) request.headers['Authorization'] = 'Bearer $token';
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }
    http.Response response;
    try {
      response = await http.Response.fromStream(
              await _http.send(request).timeout(const Duration(seconds: 25)))
          .timeout(const Duration(seconds: 40));
    } on TimeoutException {
      throw const ApiException('The server is taking too long. Try again.');
    } on http.ClientException {
      throw const ApiException(
          'Could not reach Postviora. Check your connection.');
    }
    if (response.statusCode == 401 && authenticated && retry) {
      if (_session?.accessToken == token) await _refresh();
      return _send(method, path, body: body, query: query, retry: false);
    }
    Json envelope;
    try {
      envelope = jsonDecode(utf8.decode(response.bodyBytes)) as Json;
    } catch (_) {
      throw ApiException('Unexpected server response (${response.statusCode}).',
          status: response.statusCode);
    }
    if (response.statusCode < 200 ||
        response.statusCode >= 300 ||
        envelope['success'] != true) {
      throw ApiException(envelope['message']?.toString() ?? 'Request failed.',
          status: response.statusCode);
    }
    return envelope['data'];
  }

  @override
  void dispose() {
    _http.close();
    super.dispose();
  }
}
