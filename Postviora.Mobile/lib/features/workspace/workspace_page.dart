import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';
import '../../core/postviora_repository.dart';
import '../auth/login_page.dart';
import 'composer_page.dart';
import 'scheduler_page.dart';
import 'accounts_page.dart';
import 'browse_page.dart';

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

  @override
  void initState() {
    super.initState();
    _reload();
  }

  void _reload() {
    dashboard = repo.schedulerStatus();
    // Futures belong to corresponding UI; capture errors even before a tab opens.
    dashboard.ignore();
  }

  void _refresh() => setState(_reload);

  Future<void> _compose() async {
    final changed = await Navigator.push<bool>(
        context, MaterialPageRoute(builder: (_) => ComposerPage(repo: repo)));
    if (changed == true && mounted) _refresh();
  }

  Future<void> _schedulerSettings() async {
    final changed = await Navigator.push<bool>(
        context, MaterialPageRoute(builder: (_) => SchedulerPage(repo: repo)));
    if (changed == true && mounted) _refresh();
  }

  Future<void> _signOut() async {
    try {
      await widget.api.logout();
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final titles = ['Workspace', 'Queue', 'Posts', 'Media', 'Settings'];
    return Scaffold(
      appBar: AppBar(
        backgroundColor: index == 0 ? _ink : Colors.white,
        foregroundColor: index == 0 ? Colors.white : _ink,
        title: Row(children: [
          if (index == 0) ...[
            const OrbitMark(size: 32),
            const SizedBox(width: 8)
          ],
          Text(index == 0 ? 'Postviora' : titles[index],
              style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
        actions: [
          if (index == 1)
            IconButton(
                onPressed: _schedulerSettings,
                tooltip: 'Scheduler settings',
                icon: const Icon(Icons.tune_rounded)),
          IconButton(
              onPressed: _refresh,
              tooltip: 'Refresh',
              icon: const Icon(Icons.refresh_rounded))
        ],
      ),
      body: switch (index) {
        0 => FutureBuilder<Json>(
            future: dashboard,
            builder: (context, snapshot) {
              if (snapshot.hasError) return _error(snapshot.error!, _refresh);
              if (!snapshot.hasData) return const _Skeleton();
              final d = snapshot.data!;
              final enabled = d['isEnabled'] == true;
              return RefreshIndicator(
                onRefresh: () async {
                  _refresh();
                  await dashboard;
                },
                child: ListView(
                    padding: const EdgeInsets.only(bottom: 90),
                    children: [
                      ClipPath(
                        clipper: const _WorkspaceCurve(),
                        child: Container(
                          height: 230,
                          width: double.infinity,
                          color: _ink,
                          padding: const EdgeInsets.fromLTRB(22, 8, 22, 36),
                          child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text('YOUR PUBLISHING STUDIO',
                                    style: TextStyle(
                                        color: Color(0xff91b9ff),
                                        letterSpacing: 1.3,
                                        fontSize: 10,
                                        fontWeight: FontWeight.w700)),
                                const SizedBox(height: 7),
                                const Text('Your workspace',
                                    style: TextStyle(
                                        color: Colors.white,
                                        fontSize: 27,
                                        fontWeight: FontWeight.w800,
                                        letterSpacing: -.8)),
                                const SizedBox(height: 12),
                                const Text('Published posts',
                                    style: TextStyle(
                                        color: Colors.white70, fontSize: 13)),
                                TweenAnimationBuilder<double>(
                                  tween: Tween(
                                      begin: 0,
                                      end: (d['publishedItems'] as num? ?? 0)
                                          .toDouble()),
                                  duration:
                                      MediaQuery.disableAnimationsOf(context)
                                          ? Duration.zero
                                          : const Duration(milliseconds: 750),
                                  curve: Curves.easeOutCubic,
                                  builder: (context, n, _) => Text(
                                      d['publishedItems'] == null
                                          ? '—'
                                          : n.round().toString(),
                                      style: const TextStyle(
                                          color: Colors.white,
                                          fontSize: 44,
                                          fontWeight: FontWeight.w800,
                                          letterSpacing: -1.7)),
                                ),
                              ]),
                        ),
                      ),
                      Padding(
                        padding: const EdgeInsets.fromLTRB(18, 10, 18, 0),
                        child: Column(
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              AnimatedSwitcher(
                                duration:
                                    MediaQuery.disableAnimationsOf(context)
                                        ? Duration.zero
                                        : const Duration(milliseconds: 250),
                                child: Card(
                                  key: ValueKey(enabled),
                                  child: Padding(
                                      padding: const EdgeInsets.all(16),
                                      child: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            Row(children: [
                                              Icon(
                                                  enabled
                                                      ? Icons
                                                          .play_circle_outline_rounded
                                                      : Icons
                                                          .pause_circle_outline_rounded,
                                                  color: _blue),
                                              const SizedBox(width: 10),
                                              Expanded(
                                                  child: Text(
                                                      enabled
                                                          ? 'Scheduler running'
                                                          : 'Scheduler paused',
                                                      style: const TextStyle(
                                                          fontSize: 18,
                                                          fontWeight: FontWeight
                                                              .w700))),
                                              IconButton(
                                                  onPressed: _schedulerSettings,
                                                  icon: const Icon(
                                                      Icons.tune_rounded),
                                                  tooltip:
                                                      'Scheduler settings'),
                                            ]),
                                            Text(
                                                'Every ${d['intervalMinutes'] ?? '—'} min',
                                                style: const TextStyle(
                                                    color: Color(0xff687a90))),
                                            const Divider(height: 22),
                                            Row(children: [
                                              const Icon(Icons.schedule_rounded,
                                                  size: 19, color: _blue),
                                              const SizedBox(width: 7),
                                              Expanded(
                                                  child: Text(
                                                      'Next: ${_date(d['nextRunAt'])}')),
                                              TextButton(
                                                  onPressed: () =>
                                                      setState(() => index = 1),
                                                  child: const Text('Queue'))
                                            ]),
                                          ])),
                                ),
                              ),
                              const SizedBox(height: 12),
                              Row(children: [
                                Expanded(
                                    child:
                                        _Metric('Pending', d['pendingItems'])),
                                const SizedBox(width: 8),
                                Expanded(
                                    child: _Metric(
                                        'Published', d['publishedItems'])),
                                const SizedBox(width: 8),
                                Expanded(
                                    child: _Metric(
                                        'Duplicate', d['duplicateItems'])),
                              ]),
                              const SizedBox(height: 18),
                              const Text('Latest execution',
                                  style: TextStyle(
                                      fontSize: 18,
                                      fontWeight: FontWeight.w700)),
                              Card(
                                  child: Padding(
                                      padding: const EdgeInsets.all(16),
                                      child: Row(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            const Icon(Icons.history_rounded,
                                                color: _blue),
                                            const SizedBox(width: 9),
                                            Expanded(
                                                child: Text(
                                                    d['lastExecutionMessage']
                                                            ?.toString() ??
                                                        'No executions yet.'))
                                          ]))),
                            ]),
                      ),
                    ]),
              );
            }),
        1 => BrowsePage(
            key: const ValueKey('queue'),
            repo: repo,
            kind: BrowseKind.queue,
            onChanged: _refresh),
        2 => BrowsePage(
            key: const ValueKey('history'),
            repo: repo,
            kind: BrowseKind.history),
        3 => BrowsePage(
            key: const ValueKey('media'), repo: repo, kind: BrowseKind.media),
        _ => ListView(padding: const EdgeInsets.all(18), children: [
            const Text('Your account',
                style: TextStyle(
                    fontSize: 24, fontWeight: FontWeight.w800, color: _ink)),
            const SizedBox(height: 14),
            Card(
                child: Padding(
                    padding: const EdgeInsets.all(15),
                    child: Row(children: [
                      CircleAvatar(
                          radius: 24,
                          backgroundColor: const Color(0xffe6efff),
                          child: const Icon(Icons.person_outline_rounded,
                              color: _blue, size: 25)),
                      const SizedBox(width: 13),
                      Expanded(
                          child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                            Text(
                                widget.api.session?.user['name']?.toString() ??
                                    'Account',
                                style: const TextStyle(
                                    fontSize: 16, fontWeight: FontWeight.w700)),
                            Text(
                                widget.api.session?.user['email']?.toString() ??
                                    '',
                                style: const TextStyle(
                                    color: Color(0xff687a90), fontSize: 12)),
                          ])),
                    ]))),
            const SizedBox(height: 22),
            const Text('Workspace',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            const SizedBox(height: 9),
            Card(
                child: Column(children: [
              ListTile(
                  leading: const Icon(Icons.link_rounded, color: _blue),
                  title: const Text('Social accounts'),
                  subtitle: const Text('Manage publishing destinations'),
                  trailing: const Icon(Icons.chevron_right_rounded),
                  onTap: () => Navigator.push(
                      context,
                      MaterialPageRoute(
                          builder: (_) => AccountsPage(api: widget.api)))),
              const Divider(indent: 16, endIndent: 16, height: 1),
              ListTile(
                  leading: const Icon(Icons.schedule_rounded, color: _blue),
                  title: const Text('Scheduler settings'),
                  subtitle: const Text('Drive, Sheets & interval'),
                  trailing: const Icon(Icons.chevron_right_rounded),
                  onTap: _schedulerSettings),
              const Divider(indent: 16, endIndent: 16, height: 1),
              ListTile(
                  leading: const Icon(Icons.language_rounded, color: _blue),
                  title: const Text('API endpoint'),
                  subtitle: Text(widget.api.baseUri.origin)),
            ])),
            const SizedBox(height: 22),
            const Text('Security',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            const SizedBox(height: 9),
            Card(
                child: ListTile(
                    leading: const Icon(Icons.logout_rounded,
                        color: Color(0xffb42318)),
                    title: const Text('Sign out',
                        style: TextStyle(
                            color: Color(0xffb42318),
                            fontWeight: FontWeight.w600)),
                    onTap: _signOut)),
          ]),
      },
      floatingActionButton: index == 2 || index == 0
          ? FloatingActionButton.extended(
              onPressed: _compose,
              icon: const Icon(Icons.add_rounded),
              label: const Text('Create post'))
          : null,
      bottomNavigationBar: NavigationBar(
          selectedIndex: index,
          onDestinationSelected: (value) => setState(() => index = value),
          destinations: const [
            NavigationDestination(
                icon: Icon(Icons.home_outlined), label: 'Home'),
            NavigationDestination(
                icon: Icon(Icons.event_outlined), label: 'Queue'),
            NavigationDestination(
                icon: Icon(Icons.article_outlined), label: 'Posts'),
            NavigationDestination(
                icon: Icon(Icons.photo_library_outlined), label: 'Media'),
            NavigationDestination(
                icon: Icon(Icons.settings_outlined), label: 'Settings'),
          ]),
    );
  }

  static String _date(dynamic value) {
    if (value == null) return 'Not scheduled';
    final dt = DateTime.tryParse(value.toString());
    return dt?.toLocal().toString().split('.').first ?? 'Not scheduled';
  }

  Widget _error(Object e, VoidCallback retry) => Center(
      child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            const Icon(Icons.cloud_off_rounded, size: 40),
            const SizedBox(height: 10),
            Text(e is ApiException ? e.message : 'Something went wrong.',
                textAlign: TextAlign.center),
            const SizedBox(height: 12),
            FilledButton(onPressed: retry, child: const Text('Retry'))
          ])));
}

class _Metric extends StatelessWidget {
  const _Metric(this.label, this.value);
  final String label;
  final dynamic value;
  @override
  Widget build(BuildContext context) => Card(
      child: Padding(
          padding: const EdgeInsets.all(12),
          child:
              Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: const TextStyle(fontSize: 11)),
            const SizedBox(height: 8),
            TweenAnimationBuilder<double>(
                tween: Tween(
                    begin: 0,
                    end: (value is num ? value as num : 0).toDouble()),
                duration: MediaQuery.disableAnimationsOf(context)
                    ? Duration.zero
                    : const Duration(milliseconds: 650),
                builder: (context, n, _) => Text(
                    value == null ? '—' : n.round().toString(),
                    style: const TextStyle(
                        fontSize: 26, fontWeight: FontWeight.w800)))
          ])));
}

class _Skeleton extends StatelessWidget {
  const _Skeleton();
  @override
  Widget build(BuildContext context) => ListView(
      padding: const EdgeInsets.all(18),
      children: List.generate(
          6,
          (i) => Container(
              height: i == 0 ? 125 : 71,
              margin: const EdgeInsets.only(bottom: 12),
              decoration: BoxDecoration(
                  color: const Color(0xffe6ebf2),
                  borderRadius: BorderRadius.circular(13)))));
}

class _WorkspaceCurve extends CustomClipper<Path> {
  const _WorkspaceCurve();
  @override
  Path getClip(Size size) => Path()
    ..moveTo(0, 0)
    ..lineTo(0, size.height * .91)
    ..cubicTo(size.width * .34, size.height * 1.05, size.width * .86,
        size.height * .95, size.width, size.height * .40)
    ..lineTo(size.width, 0)
    ..close();
  @override
  bool shouldReclip(covariant _WorkspaceCurve oldClipper) => false;
}
