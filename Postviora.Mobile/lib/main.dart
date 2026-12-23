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
              seedColor: postvioraBlue,
              primary: postvioraBlue,
              onPrimary: Colors.white,
              surface: Colors.white,
              outline: const Color(0xffc8d3e0),
              outlineVariant: const Color(0xffe1e7ef)),
          scaffoldBackgroundColor: const Color(0xfff5f7fa),
          cardTheme: CardThemeData(
              color: Colors.white,
              elevation: 0,
              margin: EdgeInsets.zero,
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(15),
                  side: const BorderSide(color: Color(0xffe0e7ef)))),
          floatingActionButtonTheme: FloatingActionButtonThemeData(
              backgroundColor: postvioraBlue,
              foregroundColor: Colors.white,
              elevation: 0,
              focusElevation: 0,
              hoverElevation: 0,
              highlightElevation: 0,
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14))),
          navigationBarTheme: const NavigationBarThemeData(
              backgroundColor: Colors.white,
              indicatorColor: Color(0xffe6efff),
              elevation: 0,
              height: 67),
          chipTheme: ChipThemeData(
              backgroundColor: Colors.white,
              selectedColor: const Color(0xffe6efff),
              side: const BorderSide(color: Color(0xffdfe7ef)),
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(10))),
          appBarTheme: const AppBarTheme(
              backgroundColor: Colors.white,
              foregroundColor: postvioraInk,
              surfaceTintColor: Colors.transparent,
              elevation: 0),
          textButtonTheme: TextButtonThemeData(
              style: TextButton.styleFrom(foregroundColor: postvioraBlue)),
          switchTheme: SwitchThemeData(
              trackColor: WidgetStateProperty.resolveWith((states) =>
                  states.contains(WidgetState.selected)
                      ? postvioraBlue
                      : const Color(0xffd9e3ef))),
          inputDecorationTheme: InputDecorationTheme(
            filled: true,
            fillColor: Colors.white,
            contentPadding:
                const EdgeInsets.symmetric(horizontal: 16, vertical: 17),
            border: OutlineInputBorder(
                borderRadius: BorderRadius.circular(12),
                borderSide: const BorderSide(color: Color(0xffdce4ee))),
            enabledBorder: OutlineInputBorder(
                borderRadius: BorderRadius.circular(12),
                borderSide: const BorderSide(color: Color(0xffdce4ee))),
            focusedBorder: OutlineInputBorder(
                borderRadius: BorderRadius.circular(12),
                borderSide: const BorderSide(color: postvioraBlue, width: 1.5)),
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
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                  OrbitMark(size: 56),
                  SizedBox(height: 14),
                  Text('Postviora',
                      style: TextStyle(
                          color: Colors.white,
                          fontSize: 25,
                          fontWeight: FontWeight.w800))
                ])))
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
