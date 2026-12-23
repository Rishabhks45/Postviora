import 'package:material_ui/material_ui.dart';
import 'core/api_client.dart';
import 'features/auth/login_page.dart';
import 'features/workspace/workspace_page.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(PostvioraApp(api: ApiClient()));
}

const postvioraInk = Color(0xff101b2c);
const postvioraBlue = Color(0xff0866df);

class PostvioraApp extends StatefulWidget {
  const PostvioraApp({super.key, required this.api});
  final ApiClient api;
  @override
  State<PostvioraApp> createState() => _PostvioraAppState();
}

class _PostvioraAppState extends State<PostvioraApp> {
  bool _restoring = true;
  bool _signedIn = false;
  @override
  void initState() {
    super.initState();
    widget.api.addListener(_sessionChanged);
    _restore();
  }

  Future<void> _restore() async {
    try {
      await widget.api.restore();
    } catch (_) {}
    if (!mounted) return;
    setState(() {
      _restoring = false;
      _signedIn = widget.api.session != null;
    });
  }

  void _sessionChanged() {
    if (mounted && _signedIn && widget.api.session == null) {
      setState(() => _signedIn = false);
    }
  }

  @override
  void dispose() {
    widget.api.removeListener(_sessionChanged);
    widget.api.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Postviora',
        debugShowCheckedModeBanner: false,
        theme: ThemeData(
          useMaterial3: true,
          colorScheme: ColorScheme.fromSeed(
              seedColor: postvioraBlue, surface: const Color(0xfff5f7fa)),
          scaffoldBackgroundColor: const Color(0xfff5f7fa),
          inputDecorationTheme: InputDecorationTheme(
            filled: true,
            fillColor: Colors.white,
            contentPadding:
                const EdgeInsets.symmetric(horizontal: 16, vertical: 17),
            border: OutlineInputBorder(
                borderRadius: BorderRadius.circular(12),
                borderSide: const BorderSide(color: Color(0xffdce4ee))),
          ),
          filledButtonTheme: FilledButtonThemeData(
              style: FilledButton.styleFrom(
            backgroundColor: postvioraBlue,
            minimumSize: const Size(0, 52),
            shape:
                RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
          )),
        ),
        home: _restoring
            ? const Scaffold(
                backgroundColor: postvioraInk,
                body: Center(
                    child: CircularProgressIndicator(color: Colors.white)))
            : _signedIn
                ? WorkspacePage(api: widget.api)
                : LoginPage(
                    api: widget.api,
                    onSignedIn: () {
                      if (mounted && widget.api.session != null) {
                        setState(() => _signedIn = true);
                      }
                    }),
      );
}
