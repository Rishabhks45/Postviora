import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';

class AccountsPage extends StatefulWidget {
  const AccountsPage({super.key, required this.api});
  final ApiClient api;
  @override
  State<AccountsPage> createState() => _AccountsPageState();
}

class _AccountsPageState extends State<AccountsPage> {
  late Future<List<Json>> accounts = _load();
  Future<List<Json>> _load() async =>
      (await widget.api.get('/api/social-accounts') as List)
          .map((e) => Map<String, dynamic>.from(e as Map))
          .toList();

  void _reload() => setState(() => accounts = _load());

  Future<void> _addOrEdit([Json? account]) async {
    final result = await Navigator.push<bool>(
        context,
        MaterialPageRoute(
            builder: (_) => _AccountEditor(api: widget.api, account: account)));
    if (result == true && mounted) _reload();
  }

  Future<void> _toggle(Json account) async {
    final name = account['accountName']?.toString() ?? 'this account';
    final active = account['isActive'] == true;
    final accepted = await showDialog<bool>(
        context: context,
        builder: (c) => AlertDialog(
              title: Text(active ? 'Deactivate account?' : 'Activate account?'),
              content: Text(
                  '${active ? 'Stop using ' : 'Allow publishing to '}$name?'),
              actions: [
                TextButton(
                    onPressed: () => Navigator.pop(c, false),
                    child: const Text('Cancel')),
                FilledButton(
                    onPressed: () => Navigator.pop(c, true),
                    child: const Text('Confirm'))
              ],
            ));
    if (accepted != true || !mounted) return;
    try {
      await widget.api.patch('/api/social-accounts/${account['id']}/toggle');
      if (mounted) _reload();
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(e.toString())));
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Social accounts'), actions: [
          IconButton(
              tooltip: 'Refresh',
              onPressed: _reload,
              icon: const Icon(Icons.refresh_rounded))
        ]),
        floatingActionButton: FloatingActionButton.extended(
            onPressed: _addOrEdit,
            icon: const Icon(Icons.add_link_rounded),
            label: const Text('Connect account')),
        body: FutureBuilder<List<Json>>(
            future: accounts,
            builder: (context, s) {
              if (s.hasError) {
                return Center(
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                  Text(s.error.toString()),
                  TextButton(onPressed: _reload, child: const Text('Retry'))
                ]));
              }
              if (!s.hasData) {
                return const Center(child: CircularProgressIndicator());
              }
              if (s.data!.isEmpty) {
                return const Center(
                    child: Text('No connected social accounts.'));
              }
              return ListView.builder(
                  padding: const EdgeInsets.fromLTRB(16, 16, 16, 90),
                  itemCount: s.data!.length,
                  itemBuilder: (ctx, i) {
                    final a = s.data![i];
                    return Card(
                        child: ListTile(
                      leading: CircleAvatar(
                          child: Icon(a['platform'] == 'instagram'
                              ? Icons.camera_alt_outlined
                              : Icons.public_rounded)),
                      title: Text(
                          a['accountName']?.toString() ?? 'Social account'),
                      subtitle: Text(
                          '${a['platform']?.toString() ?? ''} · ${a['isActive'] == true ? 'Active' : 'Inactive'}'),
                      onTap: () => _addOrEdit(a),
                      trailing: Switch(
                          value: a['isActive'] == true,
                          onChanged: (_) => _toggle(a)),
                    ));
                  });
            }),
      );
}

class _AccountEditor extends StatefulWidget {
  const _AccountEditor({required this.api, this.account});
  final ApiClient api;
  final Json? account;
  @override
  State<_AccountEditor> createState() => _AccountEditorState();
}

class _AccountEditorState extends State<_AccountEditor> {
  late String platform = widget.account?['platform']?.toString() ?? 'facebook';
  late final name = TextEditingController(
      text: widget.account?['accountName']?.toString() ?? '');
  late final username = TextEditingController(
      text: widget.account?['username']?.toString() ?? '');
  late final accountId = TextEditingController(
      text: widget.account?['platformAccountId']?.toString() ?? '');
  final token = TextEditingController();
  final form = GlobalKey<FormState>();
  bool busy = false, obscure = true;
  String? message;
  @override
  void dispose() {
    name.dispose();
    username.dispose();
    accountId.dispose();
    token.dispose();
    super.dispose();
  }

  Future<void> _test() async {
    if (busy || token.text.trim().isEmpty) {
      setState(() => message = 'Enter a token to test.');
      return;
    }
    setState(() {
      busy = true;
      message = null;
    });
    try {
      final r = await widget.api.post('/api/social-accounts/test-connection', {
        'platform': platform,
        'platformAccountId': accountId.text.trim(),
        'accessToken': token.text.trim(),
      }) as Map;
      if (mounted) {
        setState(
            () => message = r['message']?.toString() ?? 'Connection tested.');
      }
    } catch (_) {
      if (mounted) {
        setState(() => message =
            'Connection test failed. Verify the token and account ID.');
      }
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _save() async {
    if (busy || !form.currentState!.validate()) return;
    setState(() {
      busy = true;
      message = null;
    });
    try {
      final body = <String, dynamic>{
        'accountName': name.text.trim(),
        'username': username.text.trim(),
        'platformAccountId': accountId.text.trim(),
        if (token.text.trim().isNotEmpty) 'accessToken': token.text.trim(),
      };
      if (widget.account == null) {
        body['platform'] = platform;
        body['accountType'] = 'page';
        await widget.api.post('/api/social-accounts', body);
      } else {
        body['isActive'] = widget.account!['isActive'] == true;
        await widget.api
            .put('/api/social-accounts/${widget.account!['id']}', body);
      }
      token.clear();
      if (mounted) Navigator.pop(context, true);
    } catch (_) {
      if (mounted) {
        setState(() {
          busy = false;
          message =
              'Could not save the account. Check the account configuration.';
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(
            title: Text(
                widget.account == null ? 'Connect account' : 'Edit account')),
        body: Form(
            key: form,
            child: ListView(padding: const EdgeInsets.all(18), children: [
              DropdownButtonFormField<String>(
                  initialValue: platform,
                  decoration: const InputDecoration(labelText: 'Platform'),
                  items: const [
                    DropdownMenuItem(
                        value: 'facebook', child: Text('Facebook')),
                    DropdownMenuItem(
                        value: 'instagram', child: Text('Instagram'))
                  ],
                  onChanged: busy || widget.account != null
                      ? null
                      : (v) => setState(() => platform = v ?? 'facebook')),
              const SizedBox(height: 14),
              TextFormField(
                  controller: name,
                  enabled: !busy,
                  decoration: const InputDecoration(labelText: 'Display name'),
                  validator: (v) => (v ?? '').trim().isEmpty
                      ? 'Enter an account name.'
                      : null),
              const SizedBox(height: 14),
              TextFormField(
                  controller: username,
                  enabled: !busy,
                  decoration:
                      const InputDecoration(labelText: 'Username (optional)')),
              const SizedBox(height: 14),
              TextFormField(
                  controller: accountId,
                  enabled: !busy,
                  decoration:
                      const InputDecoration(labelText: 'Platform account ID')),
              const SizedBox(height: 14),
              TextFormField(
                  controller: token,
                  obscureText: obscure,
                  enabled: !busy,
                  autocorrect: false,
                  decoration: InputDecoration(
                      labelText: widget.account == null
                          ? 'Access token'
                          : 'New token (optional)',
                      suffixIcon: IconButton(
                          icon: Icon(obscure
                              ? Icons.visibility_outlined
                              : Icons.visibility_off_outlined),
                          onPressed: () => setState(() => obscure = !obscure))),
                  validator: (v) =>
                      widget.account == null && (v ?? '').trim().isEmpty
                          ? 'Enter an access token.'
                          : null),
              const SizedBox(height: 12),
              const Text(
                  'Tokens are submitted only to your Postviora server and never saved by the mobile app.'),
              if (message != null)
                Padding(
                    padding: const EdgeInsets.only(top: 12),
                    child: Text(message!)),
              const SizedBox(height: 16),
              OutlinedButton.icon(
                  onPressed: busy ? null : _test,
                  icon: const Icon(Icons.network_check_rounded),
                  label: const Text('Test connection')),
              FilledButton.icon(
                  onPressed: busy ? null : _save,
                  icon: const Icon(Icons.save_outlined),
                  label: const Text('Save account')),
            ])),
      );
}
