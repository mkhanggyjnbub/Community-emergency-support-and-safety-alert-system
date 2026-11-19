import 'package:flutter/material.dart';

/// The supplied Community SOS brand artwork, without recoloring or decoration.
class CommunityLogo extends StatelessWidget {
  const CommunityLogo({super.key, this.size = 60});

  final double size;

  @override
  Widget build(BuildContext context) => Image.asset(
    'assets/images/SOS_Community.png',
    width: size,
    height: size,
    fit: BoxFit.contain,
    semanticLabel: 'Community SOS',
  );
}
