import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';
import '../../core/postviora_repository.dart';

class SchedulerPage extends StatefulWidget {
  const SchedulerPage({super.key, required this.repo});
  final PostvioraRepository repo;
  @override
  State<SchedulerPage> createState() => _SchedulerPageState();
}

class _SchedulerPageState extends State<SchedulerPage> {
  final interval = TextEditingController();
  final spreadsheet = TextEditingController();
  final sheet = TextEditingController();
  final folder = TextEditingController();
  Json? state;
  String? error;
  bool busy = false, enabled = false;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final data = await widget.repo.schedulerStatus();
      if (!mounted) return;
      setState(() {
        state = data;
        error = null;
        enabled = data['isEnabled'] == true;
        interval.text = (data['intervalMinutes'] ?? 30).toString();
        spreadsheet.text = data['googleSpreadsheetId']?.toString() ?? '';
        sheet.text = data['googleSheetName']?.toString() ?? 'Sheet1';
        folder.text = data['googleDriveFolderId']?.toString() ?? '';
      });
    } catch (e) {
      if (mounted) setState(() => error = e.toString());
    }
  }

  @override
  void dispose() {
    interval.dispose();
    spreadsheet.dispose();
    sheet.dispose();
    folder.dispose();
    super.dispose();
  }

  Future<bool> _confirm(String title, String message) async =>
      await showDialog<bool>(
          context: context,
          builder: (ctx) =>
              AlertDialog(title: Text(title), content: Text(message), actions: [
                TextButton(
                    onPressed: () => Navigator.pop(ctx, false),
                    child: const Text('Cancel')),
                FilledButton(
                    onPressed: () => Navigator.pop(ctx, true),
                    child: const Text('Confirm')),
              ])) ==
      true;

  Future<void> _save() async {
    final i = int.tryParse(interval.text);
    if (i == null || i < 5 || i > 1440) {
      setState(() => error = 'Interval must be between 5 and 1440 minutes.');
      return;
    }
    if (enabled &&
        (spreadsheet.text.trim().isEmpty || folder.text.trim().isEmpty)) {
      setState(() =>
          error = 'Configure a spreadsheet and Drive folder before enabling.');
      return;
    }
    if (!await _confirm('Save scheduler settings?',
            'Updates affect the server scheduling service. Enabled queues may send real posts.') ||
        !mounted) {
      return;
    }
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await widget.repo.updateScheduler(
          enabled: enabled,
          interval: i,
          spreadsheetId: spreadsheet.text.trim(),
          sheetName: sheet.text.trim(),
          folderId: folder.text.trim());
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      if (mounted) {
        setState(() {
          error = e.toString();
          busy = false;
        });
      }
    }
  }

  Future<void> _run() async {
    if (!await _confirm('Run next queue item?',
            'The server may publish the next pending post to connected social accounts.') ||
        !mounted) {
      return;
    }
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final result = await widget.repo.trigger();
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(
          content:
              Text(result['message']?.toString() ?? 'Execution completed.')));
      await _load();
    } catch (e) {
      if (mounted) setState(() => error = e.toString());
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Scheduler')),
        body: state == null
            ? Center(
                child: error == null
                    ? const CircularProgressIndicator()
                    : Column(mainAxisSize: MainAxisSize.min, children: [
                        Text(error!),
                        TextButton(onPressed: _load, child: const Text('Retry'))
                      ]))
            : ListView(padding: const EdgeInsets.all(18), children: [
                Card(
                    child: SwitchListTile(
                        title: const Text('Automatic publishing'),
                        subtitle: const Text('Run at configured intervals'),
                        value: enabled,
                        onChanged:
                            busy ? null : (v) => setState(() => enabled = v))),
                const SizedBox(height: 10),
                TextField(
                    controller: interval,
                    enabled: !busy,
                    keyboardType: TextInputType.number,
                    decoration: const InputDecoration(
                        labelText: 'Interval (minutes)',
                        prefixIcon: Icon(Icons.timer_outlined))),
                const SizedBox(height: 18),
                const Text('Google Drive & Sheets',
                    style:
                        TextStyle(fontWeight: FontWeight.bold, fontSize: 18)),
                ListTile(
                    contentPadding: EdgeInsets.zero,
                    leading: Icon(state!['isGoogleConfigured'] == true
                        ? Icons.check_circle_outline
                        : Icons.info_outline),
                    title: Text(state!['isGoogleConfigured'] == true
                        ? 'Connected'
                        : 'Not configured'),
                    subtitle: Text(
                        state!['googleServiceAccountEmail']?.toString() ??
                            'Configure credentials on the server.')),
                TextField(
                    controller: spreadsheet,
                    enabled: !busy,
                    decoration: const InputDecoration(
                        labelText: 'Spreadsheet ID or URL')),
                const SizedBox(height: 12),
                TextField(
                    controller: sheet,
                    enabled: !busy,
                    decoration: const InputDecoration(labelText: 'Sheet name')),
                const SizedBox(height: 12),
                TextField(
                    controller: folder,
                    enabled: !busy,
                    decoration: const InputDecoration(
                        labelText: 'Drive folder ID or URL')),
                const SizedBox(height: 14),
                if (error != null)
                  Text(error!,
                      style: TextStyle(
                          color: Theme.of(context).colorScheme.error)),
                FilledButton.icon(
                    onPressed: busy ? null : _save,
                    icon: const Icon(Icons.save_outlined),
                    label: Text(busy ? 'Working…' : 'Save settings')),
                const SizedBox(height: 10),
                OutlinedButton.icon(
                    onPressed: busy ? null : _run,
                    icon: const Icon(Icons.play_arrow_rounded),
                    label: const Text('Run next item')),
              ]),
      );
}
