import 'api_client.dart';

class PostvioraRepository {
  const PostvioraRepository(this.api);
  final ApiClient api;
  Future<Json> schedulerStatus() async =>
      _map(await api.get('/api/scheduler/status'));
  Future<List<Json>> queue({String filter = 'all', String search = ''}) async =>
      _items(await api.get('/api/scheduler/queue',
          query: {'statusFilter': filter, 'search': search}));
  Future<Json> posts(
          {String? status, int page = 1, String search = ''}) async =>
      _map(await api.get('/api/posts', query: {
        'page': page.toString(),
        'pageSize': '20',
        'search': search,
        if (status != null) 'status': status
      }));
  Future<Json> media({String? type, int page = 1, String search = ''}) async =>
      _map(await api.get('/api/media', query: {
        'page': page.toString(),
        'pageSize': '24',
        'search': search,
        if (type != null) 'mediaType': type
      }));
  Future<List<Json>> accounts() async =>
      _items(await api.get('/api/posts/accounts'));
  Future<Json> accountDetails() async => _map(await api.get('/api/auth/me'));
  Future<Json> createPost(
      {required String caption,
      required List<String> mediaIds,
      required List<String> accountIds,
      required String action,
      DateTime? scheduledAt}) async {
    if (!{'publish_now', 'schedule', 'save_draft'}.contains(action)) {
      throw const ApiException('Choose a valid post action.');
    }
    return _map(await api.post('/api/posts', {
      'caption': caption,
      'mediaItemIds': mediaIds,
      'targetAccountIds': accountIds,
      'action': action,
      if (scheduledAt != null)
        'scheduledAt': scheduledAt.toUtc().toIso8601String(),
    }));
  }

  Future<Json> updateScheduler(
          {required bool enabled,
          required int interval,
          required String spreadsheetId,
          required String sheetName,
          required String folderId,
          String? credentials}) async =>
      _map(await api.put('/api/scheduler/settings', {
        'isEnabled': enabled,
        'intervalMinutes': interval,
        'googleSpreadsheetId': spreadsheetId,
        'googleSheetName': sheetName,
        'googleDriveFolderId': folderId,
        if (credentials != null) 'googleServiceAccountJson': credentials,
      }));
  Future<Json> testGoogleConnection(
          {required String credentials,
          required String spreadsheetId,
          required String sheetName,
          required String folderId}) async =>
      _map(await api.post('/api/scheduler/test-google', {
        'googleServiceAccountJson': credentials,
        'googleSpreadsheetId': spreadsheetId,
        'googleSheetName': sheetName,
        'googleDriveFolderId': folderId,
      }));
  Future<Json> trigger({int? rowIndex}) async => _map(await api.post(
      '/api/scheduler/trigger', {if (rowIndex != null) 'rowIndex': rowIndex}));
  Future<Json> scanMedia() async =>
      _map(await api.post('/api/media/scan', {'recursive': true}));
  static Json _map(dynamic v) => Map<String, dynamic>.from(v as Map);
  static List<Json> _items(dynamic v) =>
      (v as List).map((e) => Map<String, dynamic>.from(e as Map)).toList();
}
