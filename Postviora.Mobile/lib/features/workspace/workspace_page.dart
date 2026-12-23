import 'package:flutter/material.dart';
import '../../core/api_client.dart';
import '../../core/postviora_repository.dart';
import '../auth/login_page.dart';
import 'composer_page.dart';
import 'scheduler_page.dart';
import 'accounts_page.dart';

const _blue = Color(0xff0866df);
const _ink = Color(0xff101b2c);

class WorkspacePage extends StatefulWidget {
  const WorkspacePage({super.key, required this.api});
  final ApiClient api;
  @override
  State<WorkspacePage> createState() => _WorkspacePageState();
}

class _WorkspacePageState extends State<WorkspacePage> {
  late final PostvioraRepository repo = PostvioraRepository(widget.api);
  int index = 0;
  late Future<Json> dashboard;
  late Future<List<Json>> queue;
  late Future<Json> posts;
  late Future<Json> media;

  @override
  void initState() { super.initState(); _reload(); }

  void _reload() {
    dashboard = repo.schedulerStatus();
    queue = repo.queue();
    posts = repo.posts();
    media = repo.media();
    // Futures belong to corresponding UI; capture errors even before a tab opens.
    dashboard.ignore(); queue.ignore(); posts.ignore(); media.ignore();
  }

  void _refresh() => setState(_reload);

  Future<void> _compose() async {
    final changed = await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => ComposerPage(repo: repo)));
    if (changed == true && mounted) _refresh();
  }
  Future<void> _schedulerSettings() async {
    final changed = await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => SchedulerPage(repo: repo)));
    if (changed == true && mounted) _refresh();
  }

  Future<void> _signOut() async {
    try { await widget.api.logout(); } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final titles = ['Workspace', 'Queue', 'Posts', 'Media', 'Settings'];
    return Scaffold(
      appBar: AppBar(
        backgroundColor: index == 0 ? _ink : Colors.white,
        foregroundColor: index == 0 ? Colors.white : _ink,
        title: Row(children: [
          if (index == 0) ...[const OrbitMark(size: 32), const SizedBox(width: 8)],
          Text(index == 0 ? 'Postviora' : titles[index],
            style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
        actions: [if (index == 1) IconButton(onPressed: _schedulerSettings, tooltip: 'Scheduler settings', icon: const Icon(Icons.tune_rounded)), IconButton(onPressed: _refresh, tooltip: 'Refresh', icon: const Icon(Icons.refresh_rounded))],
      ),
      body: switch (index) {
        0 => FutureBuilder<Json>(future: dashboard, builder: (context, snapshot) {
          if (snapshot.hasError) return _error(snapshot.error!, _refresh);
          if (!snapshot.hasData) return const _Skeleton();
          final d = snapshot.data!;
          final enabled = d['isEnabled'] == true;
          return RefreshIndicator(onRefresh: () async { _refresh(); await dashboard; },
            child: ListView(padding: const EdgeInsets.all(18), children: [
              const Text('Your workspace', style: TextStyle(fontSize: 27, fontWeight: FontWeight.w800, color: _ink)),
              const SizedBox(height: 12),
              Container(padding: const EdgeInsets.all(20),
                decoration: BoxDecoration(color: _ink, borderRadius: BorderRadius.circular(18)),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [Icon(enabled ? Icons.play_circle_outline : Icons.pause_circle_outline,
                    color: Colors.white), const SizedBox(width: 8),
                    Text(enabled ? 'Scheduler is running' : 'Scheduler paused',
                      style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.bold))]),
                  const SizedBox(height: 12),
                  Text('Every ' + (d['intervalMinutes'] ?? '—').toString() + ' min',
                    style: const TextStyle(color: Colors.white70)),
                  const SizedBox(height: 16),
                  Text('Next run: ' + _date(d['nextRunAt']),
                    style: const TextStyle(color: Colors.white)),
                  TextButton(onPressed: () => setState(() => index = 1),
                    child: const Text('View queue →', style: TextStyle(color: Color(0xff91b9ff)))),
                ])),
              const SizedBox(height: 14),
              Row(children: [
                Expanded(child: _Metric('Pending', d['pendingItems'])),
                const SizedBox(width: 8), Expanded(child: _Metric('Published', d['publishedItems'])),
                const SizedBox(width: 8), Expanded(child: _Metric('Duplicate', d['duplicateItems'])),
              ]),
              const SizedBox(height: 20),
              const Text('Latest execution', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
              Card(child: Padding(padding: const EdgeInsets.all(16),
                child: Text(d['lastExecutionMessage']?.toString() ?? 'No executions yet.'))),
            ]));
        }),
        1 => FutureBuilder<List<Json>>(future: queue, builder: (context, s) {
          if (s.hasError) return _error(s.error!, _refresh);
          if (!s.hasData) return const _Skeleton();
          return _rows(s.data!, 'Queue is empty', 'imageName', 'status', Icons.schedule_rounded);
        }),
        2 => FutureBuilder<Json>(future: posts, builder: (context, s) {
          if (s.hasError) return _error(s.error!, _refresh);
          if (!s.hasData) return const _Skeleton();
          return _rows(_items(s.data!), 'No posts yet', 'caption', 'status', Icons.article_outlined);
        }),
        3 => FutureBuilder<Json>(future: media, builder: (context, s) {
          if (s.hasError) return _error(s.error!, _refresh);
          if (!s.hasData) return const _Skeleton();
          return _rows(_items(s.data!), 'No media yet', 'filename', 'fileSizeFormatted', Icons.photo_library_outlined);
        }),
        _ => ListView(padding: const EdgeInsets.all(16), children: [
          ListTile(leading: const Icon(Icons.account_circle_outlined),
            title: Text(widget.api.session?.user['name']?.toString() ?? 'Account'),
            subtitle: Text(widget.api.session?.user['email']?.toString() ?? '')),
          ListTile(leading: const Icon(Icons.language_rounded),
            title: const Text('API endpoint'), subtitle: Text(widget.api.baseUri.origin)),
          ListTile(leading: const Icon(Icons.link_rounded), title: const Text('Social accounts'), onTap: () => Navigator.push(context, MaterialPageRoute(builder: (_) => AccountsPage(api: widget.api)))),
          ListTile(leading: const Icon(Icons.schedule_rounded), title: const Text('Scheduler settings'), onTap: _schedulerSettings),
          ListTile(leading: const Icon(Icons.logout_rounded),
            title: const Text('Sign out'), onTap: _signOut)
        ]),
      },
      floatingActionButton: index == 2 || index == 0 ? FloatingActionButton.extended(onPressed: _compose, icon: const Icon(Icons.add_rounded), label: const Text('Create post')) : null,
      bottomNavigationBar: NavigationBar(selectedIndex: index,
        onDestinationSelected: (value) => setState(() => index = value),
        destinations: const [
          NavigationDestination(icon: Icon(Icons.home_outlined), label: 'Home'),
          NavigationDestination(icon: Icon(Icons.event_outlined), label: 'Queue'),
          NavigationDestination(icon: Icon(Icons.article_outlined), label: 'Posts'),
          NavigationDestination(icon: Icon(Icons.photo_library_outlined), label: 'Media'),
          NavigationDestination(icon: Icon(Icons.settings_outlined), label: 'Settings'),
        ]),
    );
  }

  static List<Json> _items(Json data) => (data['items'] as List? ?? [])
    .map((e) => Map<String, dynamic>.from(e as Map)).toList();
  static String _date(dynamic value) {
    if (value == null) return 'Not scheduled';
    final dt = DateTime.tryParse(value.toString());
    return dt?.toLocal().toString().split('.').first ?? 'Not scheduled';
  }

  Widget _rows(List<Json> items, String empty, String title, String subtitle, IconData icon) {
    if (items.isEmpty) return Center(child: Text(empty));
    return RefreshIndicator(onRefresh: () async { _refresh(); },
      child: ListView.separated(padding: const EdgeInsets.all(16),
        itemCount: items.length, separatorBuilder: (_, __) => const SizedBox(height: 8),
        itemBuilder: (context, i) => Card(
          child: ListTile(leading: Icon(icon, color: _blue),
            title: Text(items[i][title]?.toString() ?? 'Untitled', maxLines: 2, overflow: TextOverflow.ellipsis),
            subtitle: Text(items[i][subtitle]?.toString() ?? ''),
          ))));
  }

  Widget _error(Object e, VoidCallback retry) => Center(child: Padding(
    padding: const EdgeInsets.all(24), child: Column(mainAxisSize: MainAxisSize.min,
      children: [const Icon(Icons.cloud_off_rounded, size: 40), const SizedBox(height: 10),
        Text(e is ApiException ? e.message : 'Something went wrong.', textAlign: TextAlign.center),
        const SizedBox(height: 12), FilledButton(onPressed: retry, child: const Text('Retry'))])));
}

class _Metric extends StatelessWidget {
  const _Metric(this.label, this.value);
  final String label;
  final dynamic value;
  @override
  Widget build(BuildContext context) => Card(child: Padding(
    padding: const EdgeInsets.all(12), child: Column(crossAxisAlignment: CrossAxisAlignment.start,
      children: [Text(label, style: const TextStyle(fontSize: 11)),
        const SizedBox(height: 8), TweenAnimationBuilder<double>(
          tween: Tween(begin: 0, end: (value is num ? value as num : 0).toDouble()),
          duration: MediaQuery.disableAnimationsOf(context) ? Duration.zero : const Duration(milliseconds: 650),
          builder: (context, n, _) => Text(value == null ? '—' : n.round().toString(),
            style: const TextStyle(fontSize: 26, fontWeight: FontWeight.w800))) ])));
}

class _Skeleton extends StatelessWidget {
  const _Skeleton();
  @override
  Widget build(BuildContext context) => ListView(
    padding: const EdgeInsets.all(18),
    children: List.generate(6, (i) => Container(
      height: i == 0 ? 125 : 71, margin: const EdgeInsets.only(bottom: 12),
      decoration: BoxDecoration(color: const Color(0xffe6ebf2), borderRadius: BorderRadius.circular(13)))));
}
