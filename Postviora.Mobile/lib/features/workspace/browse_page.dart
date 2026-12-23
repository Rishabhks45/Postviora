import 'dart:async';
import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';
import '../../core/postviora_repository.dart';

enum BrowseKind { queue, history, media }

class BrowsePage extends StatefulWidget {
  const BrowsePage(
      {super.key, required this.repo, required this.kind, this.onChanged});
  final PostvioraRepository repo;
  final BrowseKind kind;
  final VoidCallback? onChanged;
  @override
  State<BrowsePage> createState() => _BrowsePageState();
}

class _BrowsePageState extends State<BrowsePage> {
  late Future<_BrowseResult> data = _load();
  final search = TextEditingController();
  Timer? debounce;
  String filter = 'all';
  int page = 1;
  bool acting = false;
  List<String> get filters => switch (widget.kind) {
        BrowseKind.queue => [
            'all',
            'pending',
            'published',
            'duplicate',
            'missing'
          ],
        BrowseKind.history => [
            'all',
            'draft',
            'scheduled',
            'published',
            'failed'
          ],
        BrowseKind.media => ['all', 'image', 'video'],
      };
  Future<_BrowseResult> _load() async {
    final f = filter == 'all' ? null : filter;
    final s = search.text.trim();
    if (widget.kind == BrowseKind.queue) {
      return _BrowseResult(
          await widget.repo.queue(filter: filter, search: s), false);
    }
    final response = widget.kind == BrowseKind.history
        ? await widget.repo.posts(status: f, page: page, search: s)
        : await widget.repo.media(type: f, page: page, search: s);
    final items = (response['items'] as List? ?? [])
        .map((e) => Map<String, dynamic>.from(e as Map))
        .toList();
    return _BrowseResult(items, response['hasNextPage'] == true);
  }

  void _reload({bool reset = false}) => setState(() {
        if (reset) page = 1;
        data = _load();
      });
  @override
  void dispose() {
    debounce?.cancel();
    search.dispose();
    super.dispose();
  }

  Future<void> _trigger(Json row) async {
    if (acting) return;
    final confirmed = await showDialog<bool>(
        context: context,
        builder: (c) => AlertDialog(
              title: const Text('Publish selected queue item?'),
              content: Text(row['imageName']?.toString() ??
                  'This may publish a real social media post.'),
              actions: [
                TextButton(
                    onPressed: () => Navigator.pop(c, false),
                    child: const Text('Cancel')),
                FilledButton(
                    onPressed: () => Navigator.pop(c, true),
                    child: const Text('Confirm'))
              ],
            ));
    if (confirmed != true || !mounted) return;
    setState(() => acting = true);
    try {
      final result =
          await widget.repo.trigger(rowIndex: (row['rowIndex'] as num).toInt());
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(
            content:
                Text(result['message']?.toString() ?? 'Queue processed.')));
        _reload();
        widget.onChanged?.call();
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(e.toString())));
      }
    } finally {
      if (mounted) setState(() => acting = false);
    }
  }

  Future<void> _scan() async {
    if (acting) return;
    setState(() => acting = true);
    try {
      final r = await widget.repo.scanMedia();
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(
            content: Text(r['message']?.toString() ?? 'Scan complete.')));
        _reload(reset: true);
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(e.toString())));
      }
    } finally {
      if (mounted) setState(() => acting = false);
    }
  }

  // Only the known API origin and media preview path may be used for remote thumbnails.
  Uri? _preview(Json item) {
    final path = item['previewUrl']?.toString() ?? '';
    final uri = widget.repo.api.baseUri.resolve(path);
    if (uri.origin != widget.repo.api.baseUri.origin ||
        !RegExp(r'^/api/media/[a-fA-F0-9-]{36}/preview$').hasMatch(uri.path)) {
      return null;
    }
    return uri;
  }

  @override
  Widget build(BuildContext context) => Column(children: [
        Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 8),
            child: Row(children: [
              Expanded(
                  child: TextField(
                      controller: search,
                      onChanged: (_) {
                        debounce?.cancel();
                        debounce = Timer(const Duration(milliseconds: 350), () {
                          if (mounted) _reload(reset: true);
                        });
                      },
                      decoration: const InputDecoration(
                          hintText: 'Search...',
                          prefixIcon: Icon(Icons.search_rounded),
                          isDense: true))),
              if (widget.kind == BrowseKind.media) ...[
                const SizedBox(width: 8),
                IconButton.filledTonal(
                    onPressed: acting ? null : _scan,
                    icon: const Icon(Icons.sync_rounded),
                    tooltip: 'Scan Drive folder'),
              ],
            ])),
        SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Row(
                children: filters
                    .map((f) => Padding(
                        padding: const EdgeInsets.only(right: 8),
                        child: ChoiceChip(
                            label: Text(f[0].toUpperCase() + f.substring(1)),
                            selected: f == filter,
                            onSelected: (_) {
                              filter = f;
                              _reload(reset: true);
                            })))
                    .toList())),
        const SizedBox(height: 4),
        Expanded(
            child: FutureBuilder<_BrowseResult>(
                future: data,
                builder: (context, s) {
                  if (s.hasError) {
                    return Center(
                        child: Padding(
                            padding: const EdgeInsets.all(20),
                            child: Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  const Icon(Icons.cloud_off_rounded, size: 36),
                                  Text(s.error.toString(),
                                      textAlign: TextAlign.center),
                                  TextButton(
                                      onPressed: _reload,
                                      child: const Text('Retry'))
                                ])));
                  }
                  if (!s.hasData) {
                    return _BrowserSkeleton(
                        media: widget.kind == BrowseKind.media);
                  }
                  final items = s.data!.items;
                  if (items.isEmpty) {
                    return const Center(child: Text('No matching items.'));
                  }
                  final isMedia = widget.kind == BrowseKind.media;
                  final list = isMedia
                      ? GridView.builder(
                          padding: const EdgeInsets.fromLTRB(16, 8, 16, 90),
                          gridDelegate:
                              const SliverGridDelegateWithFixedCrossAxisCount(
                                  crossAxisCount: 2,
                                  crossAxisSpacing: 10,
                                  mainAxisSpacing: 10,
                                  childAspectRatio: .82),
                          itemCount: items.length,
                          itemBuilder: (context, i) => _media(items[i]),
                        )
                      : ListView.separated(
                          padding: const EdgeInsets.fromLTRB(16, 8, 16, 90),
                          itemCount: items.length,
                          separatorBuilder: (_, __) =>
                              const SizedBox(height: 8),
                          itemBuilder: (context, i) => _row(items[i]));
                  return Column(children: [
                    Expanded(
                        child: RefreshIndicator(
                            onRefresh: () async {
                              _reload();
                              await data;
                            },
                            child: list)),
                    if (widget.kind != BrowseKind.queue &&
                        (page > 1 || s.data!.next))
                      Row(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            IconButton(
                                onPressed: page > 1
                                    ? () {
                                        page--;
                                        _reload();
                                      }
                                    : null,
                                icon: const Icon(Icons.chevron_left_rounded)),
                            Text('Page $page'),
                            IconButton(
                                onPressed: s.data!.next
                                    ? () {
                                        page++;
                                        _reload();
                                      }
                                    : null,
                                icon: const Icon(Icons.chevron_right_rounded)),
                          ]),
                  ]);
                })),
      ]);

  Widget _media(Json item) {
    final isImage = item['mimeType']?.toString().startsWith('image/') == true;
    final preview = isImage ? _preview(item) : null;
    return Card(
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: () => showDialog<void>(
              context: context,
              builder: (c) => AlertDialog(
                      title: Text(item['filename']?.toString() ?? 'Media'),
                      content: Column(mainAxisSize: MainAxisSize.min, children: [
                        if (preview != null)
                          Image.network(preview.toString(),
                              errorBuilder: (_, __, ___) => const Icon(
                                  Icons.broken_image_outlined,
                                  size: 60)),
                        Text(item['mimeType']?.toString() ?? ''),
                        Text(item['fileSizeFormatted']?.toString() ?? ''),
                      ]),
                      actions: [
                        TextButton(
                            onPressed: () => Navigator.pop(c),
                            child: const Text('Close'))
                      ])),
          child:
              Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Expanded(
                child: ColoredBox(
                    color: const Color(0xffe4ebf5),
                    child: preview != null
                        ? Image.network(preview.toString(),
                            fit: BoxFit.cover,
                            errorBuilder: (_, __, ___) => const Icon(
                                Icons.broken_image_outlined,
                                size: 36))
                        : Icon(
                            isImage
                                ? Icons.image_outlined
                                : Icons.video_library_outlined,
                            size: 39))),
            Padding(
                padding: const EdgeInsets.all(10),
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(item['filename']?.toString() ?? 'Media',
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(fontWeight: FontWeight.w700)),
                      Text(item['fileSizeFormatted']?.toString() ?? '',
                          style: const TextStyle(fontSize: 11)),
                    ])),
          ]),
        ));
  }

  Widget _row(Json item) {
    final q = widget.kind == BrowseKind.queue;
    final title = item[q ? 'imageName' : 'caption']?.toString() ?? 'Untitled';
    final status = item['status']?.toString() ?? '';
    final pending = q &&
        status.toLowerCase() == 'pending' &&
        item['fileExists'] == true &&
        item['isDuplicate'] != true;
    return Card(
        child: ListTile(
      leading: Icon(q ? Icons.schedule_rounded : Icons.article_outlined),
      title: Text(title.isEmpty ? 'Untitled' : title,
          maxLines: 2, overflow: TextOverflow.ellipsis),
      subtitle: Text(status +
          (item['statusDetail'] != null ? ' · ${item['statusDetail']}' : '')),
      trailing: pending
          ? IconButton(
              onPressed: acting ? null : () => _trigger(item),
              tooltip: 'Run selected item',
              icon: const Icon(Icons.play_circle_outline_rounded))
          : null,
      onTap: () => showDialog<void>(
          context: context,
          builder: (c) => AlertDialog(
                  title: Text(title, maxLines: 3),
                  content: SingleChildScrollView(
                      child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                        Text('Status: $status'),
                        const SizedBox(height: 8),
                        if (item['caption'] != null)
                          Text(item['caption'].toString()),
                        if (item['targets'] is List)
                          ...((item['targets'] as List).map((t) => ListTile(
                              contentPadding: EdgeInsets.zero,
                              title: Text(
                                  t['accountName']?.toString() ?? 'Account'),
                              subtitle: Text((t['status']?.toString() ?? '') +
                                  (t['errorMessage'] != null
                                      ? ' · ${t['errorMessage']}'
                                      : ''))))),
                      ])),
                  actions: [
                    TextButton(
                        onPressed: () => Navigator.pop(c),
                        child: const Text('Close'))
                  ])),
    ));
  }
}

class _BrowseResult {
  const _BrowseResult(this.items, this.next);
  final List<Json> items;
  final bool next;
}

class _BrowserSkeleton extends StatelessWidget {
  const _BrowserSkeleton({required this.media});
  final bool media;
  @override
  Widget build(BuildContext context) {
    final boxes = List.generate(
        6,
        (_) => Container(
            height: media ? 150 : 75,
            margin: const EdgeInsets.only(bottom: 10),
            decoration: BoxDecoration(
                color: const Color(0xffe6ebf2),
                borderRadius: BorderRadius.circular(12))));
    return media
        ? GridView.count(
            padding: const EdgeInsets.all(16),
            crossAxisSpacing: 10,
            crossAxisCount: 2,
            children: boxes)
        : ListView(padding: const EdgeInsets.all(16), children: boxes);
  }
}
