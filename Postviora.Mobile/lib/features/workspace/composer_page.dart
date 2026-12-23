import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';
import '../../core/postviora_repository.dart';

class ComposerPage extends StatefulWidget {
  const ComposerPage({super.key, required this.repo});
  final PostvioraRepository repo;
  @override
  State<ComposerPage> createState() => _ComposerPageState();
}

class _ComposerPageState extends State<ComposerPage> {
  final caption = TextEditingController();
  final Set<String> targets = {};
  final Set<String> media = {};
  late Future<List<Json>> accounts = widget.repo.accounts();
  late Future<Json> assets = widget.repo.media();
  String action = 'save_draft';
  DateTime? scheduled;
  bool busy = false;
  String? error;

  @override
  void dispose() {
    caption.dispose();
    super.dispose();
  }

  Future<void> _pickDate() async {
    final now = DateTime.now();
    final d = await showDatePicker(
        context: context,
        firstDate: now,
        lastDate: now.add(const Duration(days: 365)),
        initialDate: now);
    if (d == null || !mounted) return;
    final t = await showTimePicker(
        context: context,
        initialTime:
            TimeOfDay.fromDateTime(now.add(const Duration(minutes: 10))));
    if (t != null && mounted) {
      setState(
          () => scheduled = DateTime(d.year, d.month, d.day, t.hour, t.minute));
    }
  }

  Future<void> _submit() async {
    if (busy) return;
    String? invalid;
    if (caption.text.trim().isEmpty && media.isEmpty) {
      invalid = 'Add a caption or select media.';
    } else if (action != 'save_draft' && targets.isEmpty) {
      invalid = 'Select at least one social account.';
    } else if (action == 'schedule' &&
        (scheduled == null || !scheduled!.isAfter(DateTime.now()))) {
      invalid = 'Choose a future date and time.';
    }
    if (invalid != null) {
      setState(() => error = invalid);
      return;
    }
    if (action != 'save_draft') {
      final confirmed = await showDialog<bool>(
          context: context,
          builder: (c) => AlertDialog(
                title: Text(action == 'publish_now'
                    ? 'Publish now?'
                    : 'Schedule this post?'),
                content: Text(
                    'This will use ${targets.length} selected social account(s).'),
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
    }
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final result = await widget.repo.createPost(
          caption: caption.text.trim(),
          mediaIds: media.toList(),
          accountIds: targets.toList(),
          action: action,
          scheduledAt: scheduled);
      if (!mounted) return;
      final targetResults = result['targets'] as List? ?? [];
      final failures = targetResults
          .where((t) => t is Map && t['status'] == 'failed')
          .length;
      if (failures > 0) {
        setState(() {
          error =
              '$failures target(s) failed. Check Post history before retrying.';
          busy = false;
        });
        return;
      }
      Navigator.pop(context, true);
    } catch (e) {
      if (mounted) {
        setState(() {
          error = e is ApiException
              ? e.message
              : 'Unable to save post. Check history before retrying.';
          busy = false;
        });
      }
    }
  }

  Widget _failure(Object? e, VoidCallback retry) => ListTile(
        leading: const Icon(Icons.cloud_off_outlined),
        title: Text(e is ApiException ? e.message : 'Could not load.'),
        trailing: TextButton(onPressed: retry, child: const Text('Retry')),
      );
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Create post')),
        body: ListView(padding: const EdgeInsets.all(18), children: [
          const Text('Publish to',
              style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          FutureBuilder<List<Json>>(
              future: accounts,
              builder: (context, s) {
                if (s.hasError) {
                  return _failure(s.error,
                      () => setState(() => accounts = widget.repo.accounts()));
                }
                if (!s.hasData) return const LinearProgressIndicator();
                final active =
                    s.data!.where((x) => x['isActive'] == true).toList();
                if (active.isEmpty) {
                  return const Text(
                      'No active social accounts. Connect one from settings.');
                }
                return Column(
                    children: active.map((a) {
                  final id = a['id'].toString();
                  return CheckboxListTile(
                      value: targets.contains(id),
                      onChanged: busy
                          ? null
                          : (v) => setState(() =>
                              v == true ? targets.add(id) : targets.remove(id)),
                      title: Text(a['accountName']?.toString() ?? 'Account'),
                      subtitle: Text(a['platform']?.toString() ?? ''),
                      secondary: const Icon(Icons.public_rounded));
                }).toList());
              }),
          const SizedBox(height: 16),
          TextField(
              controller: caption,
              maxLines: 5,
              enabled: !busy,
              decoration: const InputDecoration(
                  labelText: 'Caption', hintText: 'Write your caption...')),
          const SizedBox(height: 16),
          Text('Media · ${media.length} selected',
              style:
                  const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          FutureBuilder<Json>(
              future: assets,
              builder: (context, s) {
                if (s.hasError) {
                  return _failure(s.error,
                      () => setState(() => assets = widget.repo.media()));
                }
                if (!s.hasData) return const LinearProgressIndicator();
                final list = s.data!['items'] as List? ?? [];
                if (list.isEmpty) return const Text('Media library is empty.');
                return Column(
                    children: list.map((a) {
                  final id = a['id'].toString();
                  return CheckboxListTile(
                      title: Text(a['filename']?.toString() ?? 'Media'),
                      subtitle: Text(a['fileSizeFormatted']?.toString() ?? ''),
                      secondary: Icon(
                          a['mimeType']?.toString().startsWith('video') == true
                              ? Icons.video_library_outlined
                              : Icons.image_outlined),
                      value: media.contains(id),
                      onChanged: busy
                          ? null
                          : (v) => setState(() =>
                              v == true ? media.add(id) : media.remove(id)));
                }).toList());
              }),
          const SizedBox(height: 16),
          DropdownButtonFormField<String>(
              initialValue: action,
              decoration: const InputDecoration(labelText: 'Action'),
              items: const [
                DropdownMenuItem(
                    value: 'save_draft', child: Text('Save draft')),
                DropdownMenuItem(value: 'schedule', child: Text('Schedule')),
                DropdownMenuItem(
                    value: 'publish_now', child: Text('Publish now'))
              ],
              onChanged: busy
                  ? null
                  : (v) => setState(() => action = v ?? 'save_draft')),
          if (action == 'schedule')
            ListTile(
                leading: const Icon(Icons.event_outlined),
                title: Text(scheduled?.toString().split('.').first ??
                    'Choose date and time'),
                onTap: busy ? null : _pickDate),
          if (error != null)
            Padding(
                padding: const EdgeInsets.only(top: 12),
                child: Text(error!,
                    style:
                        TextStyle(color: Theme.of(context).colorScheme.error))),
          const SizedBox(height: 16),
          FilledButton.icon(
              onPressed: busy ? null : _submit,
              icon: busy
                  ? const SizedBox(
                      width: 16,
                      height: 16,
                      child: CircularProgressIndicator(strokeWidth: 2))
                  : const Icon(Icons.check_rounded),
              label: Text(busy
                  ? 'Saving…'
                  : action == 'save_draft'
                      ? 'Save draft'
                      : 'Review and confirm')),
        ]),
      );
}
