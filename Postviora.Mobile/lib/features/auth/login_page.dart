import 'package:material_ui/material_ui.dart';
import '../../core/api_client.dart';

const _ink = Color(0xff101b2c);
const _blue = Color(0xff0866df);

/// The same surface is used for splash, login and the dashboard reveal.
/// Its asymmetric path sweeps upward to the right, rather than using a photo.
class AuthCurve extends CustomClipper<Path> {
  const AuthCurve(this.reveal);
  final double reveal;
  @override
  Path getClip(Size size) {
    final w = size.width;
    final h = size.height;
    final k = reveal.clamp(0.0, 1.0).toDouble();
    final left = h * (0.26 + 0.76 * k);
    final middle = h * (0.40 + 0.64 * k);
    final right = h * (0.05 + 0.99 * k);
    return Path()
      ..moveTo(0, 0)
      ..lineTo(0, left)
      ..cubicTo(w * .29, middle, w * .82, middle, w, right)
      ..lineTo(w, 0)
      ..close();
  }

  @override
  bool shouldReclip(covariant AuthCurve oldClipper) =>
      oldClipper.reveal != reveal;
}

/// Icon from the existing Orbit P geometry, drawn as vectors.
class OrbitMark extends StatelessWidget {
  const OrbitMark({super.key, this.size = 44, this.color = Colors.white});
  final double size;
  final Color color;
  @override
  Widget build(BuildContext context) => SizedBox(
        height: size,
        width: size,
        child: CustomPaint(painter: _OrbitPainter(color)),
      );
}

class _OrbitPainter extends CustomPainter {
  _OrbitPainter(this.color);
  final Color color;
  @override
  void paint(Canvas canvas, Size size) {
    canvas.save();
    canvas.scale(size.width / 100, size.height / 100);
    final p = Path()
      ..moveTo(12, 23)
      ..quadraticBezierTo(12, 12, 23, 12)
      ..lineTo(60, 12)
      ..cubicTo(75, 12, 87, 22.6, 87, 37.3)
      ..cubicTo(87, 53, 74.8, 65, 58.8, 65)
      ..lineTo(34, 65)
      ..lineTo(34, 60.5)
      ..cubicTo(34, 54.2, 39.3, 49, 46, 49)
      ..lineTo(58.3, 49)
      ..cubicTo(64, 49, 68.1, 44.8, 68.1, 39.1)
      ..cubicTo(68.1, 33.5, 64, 29, 58.3, 29)
      ..lineTo(29, 29)
      ..lineTo(29, 76)
      ..lineTo(62, 76)
      ..lineTo(62, 79.5)
      ..cubicTo(62, 85.3, 57.1, 89, 50.8, 89)
      ..lineTo(17, 89)
      ..quadraticBezierTo(12, 89, 12, 84)
      ..close();
    canvas.drawPath(p, Paint()..color = color);
    canvas.drawRRect(
        RRect.fromRectAndRadius(
            const Rect.fromLTWH(68, 70, 13.5, 13.5), const Radius.circular(3)),
        Paint()..color = const Color(0xff21a7e8));
    canvas.restore();
  }

  @override
  bool shouldRepaint(covariant _OrbitPainter oldDelegate) =>
      oldDelegate.color != color;
}

class LoginPage extends StatefulWidget {
  const LoginPage({super.key, required this.api, required this.onSignedIn});
  final ApiClient api;
  final VoidCallback onSignedIn;
  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage>
    with SingleTickerProviderStateMixin {
  final _form = GlobalKey<FormState>();
  final _email = TextEditingController();
  final _password = TextEditingController();
  late final AnimationController _motion;
  bool _busy = false;
  bool _hidden = true;
  String? _error;
  bool _started = false;

  @override
  void initState() {
    super.initState();
    _motion = AnimationController(
        vsync: this, duration: const Duration(milliseconds: 800), value: 1);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    if (MediaQuery.disableAnimationsOf(context)) {
      _motion.value = 0;
    } else {
      Future<void>.delayed(const Duration(milliseconds: 350), () {
        if (mounted) _motion.reverse();
      });
    }
  }

  Future<void> _login() async {
    if (_busy || !_form.currentState!.validate()) return;
    FocusScope.of(context).unfocus();
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.api.login(_email.text, _password.text);
      if (!mounted) return;
      _password.clear();
      if (!MediaQuery.disableAnimationsOf(context)) {
        await _motion.forward();
      }
      if (mounted) widget.onSignedIn();
    } catch (e) {
      if (mounted) {
        setState(() {
          _error =
              e is ApiException ? e.message : 'Unable to sign in. Try again.';
          _busy = false;
        });
      }
    }
  }

  @override
  void dispose() {
    _motion.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final reduced = MediaQuery.disableAnimationsOf(context);
    return Scaffold(
      body: LayoutBuilder(builder: (context, limits) {
        final h = limits.maxHeight;
        final w = limits.maxWidth;
        final safeTop = MediaQuery.paddingOf(context).top;
        return AnimatedBuilder(
            animation: _motion,
            builder: (context, _) {
              final p = Curves.easeInOutCubic.transform(_motion.value);
              return Stack(children: [
                Positioned.fill(
                    child: ClipPath(
                        clipper: AuthCurve(p),
                        child: const ColoredBox(color: _ink))),
                Positioned(
                    left: 24,
                    right: 24,
                    top: safeTop + 34 + (h / 2 - safeTop - 75) * p,
                    child: Align(
                        alignment: Alignment.lerp(
                            Alignment.centerLeft, Alignment.center, p)!,
                        child: const Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              OrbitMark(size: 45),
                              SizedBox(width: 8),
                              Text('Postviora',
                                  style: TextStyle(
                                      color: Colors.white,
                                      fontSize: 25,
                                      fontWeight: FontWeight.w800,
                                      letterSpacing: -.7)),
                            ]))),
                if (p < .65)
                  Positioned(
                      left: 24,
                      top: safeTop + 100,
                      right: 24,
                      child: Opacity(
                          opacity: (1 - p / .65).clamp(0.0, 1.0).toDouble(),
                          child: const Text('Create more. Post smarter.',
                              style: TextStyle(
                                  color: Colors.white70, fontSize: 14)))),
                if (p < .97)
                  Positioned.fill(
                    top: h * .33 + p * 100,
                    child: IgnorePointer(
                      ignoring: p > .1,
                      child: Opacity(
                        opacity: (1 - p).clamp(0.0, 1.0).toDouble(),
                        child: SingleChildScrollView(
                          padding: const EdgeInsets.fromLTRB(24, 12, 24, 30),
                          child: Form(
                              key: _form,
                              child: Column(
                                  crossAxisAlignment:
                                      CrossAxisAlignment.stretch,
                                  children: [
                                    const Text('Welcome back',
                                        style: TextStyle(
                                            color: _ink,
                                            fontWeight: FontWeight.w800,
                                            fontSize: 30,
                                            letterSpacing: -.8)),
                                    const SizedBox(height: 8),
                                    const Text(
                                        'Sign in to your social workspace.',
                                        style: TextStyle(
                                            color: Color(0xff6b7b90))),
                                    const SizedBox(height: 26),
                                    TextFormField(
                                        controller: _email,
                                        keyboardType:
                                            TextInputType.emailAddress,
                                        autofillHints: const [
                                          AutofillHints.username,
                                          AutofillHints.email
                                        ],
                                        textInputAction: TextInputAction.next,
                                        enabled: !_busy,
                                        decoration: const InputDecoration(
                                            labelText: 'Email address',
                                            prefixIcon: Icon(
                                                Icons.alternate_email_rounded)),
                                        validator: (v) => (v ?? '')
                                                .contains('@')
                                            ? null
                                            : 'Enter a valid email address.'),
                                    const SizedBox(height: 16),
                                    TextFormField(
                                        controller: _password,
                                        obscureText: _hidden,
                                        enabled: !_busy,
                                        autofillHints: const [
                                          AutofillHints.password
                                        ],
                                        textInputAction: TextInputAction.done,
                                        onFieldSubmitted: (_) => _login(),
                                        decoration: InputDecoration(
                                            labelText: 'Password',
                                            prefixIcon: const Icon(
                                                Icons.lock_outline_rounded),
                                            suffixIcon: IconButton(
                                                tooltip: _hidden
                                                    ? 'Show password'
                                                    : 'Hide password',
                                                onPressed: () => setState(
                                                    () => _hidden = !_hidden),
                                                icon: Icon(_hidden
                                                    ? Icons.visibility_outlined
                                                    : Icons
                                                        .visibility_off_outlined))),
                                        validator: (v) => (v ?? '').isEmpty
                                            ? 'Enter your password.'
                                            : null),
                                    if (_error != null)
                                      Padding(
                                          padding:
                                              const EdgeInsets.only(top: 8),
                                          child: Text(_error!,
                                              style: TextStyle(
                                                  color: Theme.of(context)
                                                      .colorScheme
                                                      .error))),
                                    const SizedBox(height: 13),
                                    Align(
                                        alignment: Alignment.centerRight,
                                        child: TextButton(
                                            onPressed: _busy
                                                ? null
                                                : () => showDialog<void>(
                                                    context: context,
                                                    builder: (context) =>
                                                        AlertDialog(
                                                            title: const Text(
                                                                'Password recovery'),
                                                            content: const Text('Password recovery is not enabled on this server. Contact your workspace administrator.'),
                                                            actions: [
                                                              TextButton(
                                                                  onPressed: () =>
                                                                      Navigator.pop(
                                                                          context),
                                                                  child:
                                                                      const Text(
                                                                          'OK'))
                                                            ])),
                                            child: const Text(
                                                'Forgot password?'))),
                                    Center(
                                        child: AnimatedContainer(
                                            duration: reduced
                                                ? Duration.zero
                                                : const Duration(
                                                    milliseconds: 300),
                                            curve: Curves.easeInOutCubic,
                                            width: _busy ? 64 : w - 48,
                                            height: 52,
                                            child: FilledButton(
                                                onPressed:
                                                    _busy ? null : _login,
                                                style: FilledButton.styleFrom(
                                                    disabledBackgroundColor:
                                                        _blue,
                                                    padding: EdgeInsets.zero,
                                                    shape: RoundedRectangleBorder(
                                                        borderRadius:
                                                            BorderRadius
                                                                .circular(_busy
                                                                    ? 26
                                                                    : 13))),
                                                child: _busy
                                                    ? const SizedBox(
                                                        width: 19,
                                                        height: 19,
                                                        child:
                                                            CircularProgressIndicator(
                                                                strokeWidth: 2,
                                                                color: Colors
                                                                    .white))
                                                    : const Row(
                                                        mainAxisAlignment:
                                                            MainAxisAlignment
                                                                .center,
                                                        children: [
                                                            Text('Sign in',
                                                                style: TextStyle(
                                                                    fontWeight:
                                                                        FontWeight
                                                                            .w700)),
                                                            SizedBox(width: 10),
                                                            Icon(
                                                                Icons
                                                                    .arrow_forward_rounded,
                                                                size: 18)
                                                          ])))),
                                    const SizedBox(height: 20),
                                    const Row(
                                        mainAxisAlignment:
                                            MainAxisAlignment.center,
                                        children: [
                                          Icon(Icons.verified_user_outlined,
                                              size: 16,
                                              color: Color(0xff6b7b90)),
                                          SizedBox(width: 7),
                                          Flexible(
                                              child: Text(
                                                  'Secure session · Encrypted connection',
                                                  textAlign: TextAlign.center,
                                                  style: TextStyle(
                                                      color: Color(0xff6b7b90),
                                                      fontSize: 11))),
                                        ]),
                                  ])),
                        ),
                      ),
                    ),
                  ),
              ]);
            });
      }),
    );
  }
}
