import 'package:flutter/foundation.dart';

import '../data/repositories/rescue_repository.dart';
import '../models/app_failure.dart';
import '../models/rescue_model.dart';

class RescueProvider extends ChangeNotifier {
  RescueProvider(this.repository);

  final RescueRepository repository;
  List<RescueModel> requests = const [];
  bool loading = false;
  String? error;
  final Set<String> _accepting = <String>{};
  int _revision = 0;

  bool isAccepting(String sosRequestId) => _accepting.contains(sosRequestId);

  Future<void> load() async {
    if (loading) return;
    final revision = _revision;
    loading = true;
    error = null;
    notifyListeners();
    try {
      final loaded = await repository.getRescues();
      if (revision == _revision) requests = loaded;
    } catch (failure) {
      if (revision == _revision) {
        error = failure is AppFailure
            ? failure.message
            : 'Unable to load nearby SOS requests.';
      }
    } finally {
      if (revision == _revision) {
        loading = false;
        notifyListeners();
      }
    }
  }

  Future<void> accept(String sosRequestId) async {
    if (!_accepting.add(sosRequestId)) return;
    final revision = _revision;
    error = null;
    notifyListeners();
    try {
      final accepted = await repository.accept(sosRequestId);
      if (revision != _revision) return;
      requests = requests
          .map(
            (item) => item.sosRequestId == sosRequestId
                ? item.copyWith(
                    rescueRequestId: accepted.rescueRequestId,
                    supportStatus: accepted.status,
                  )
                : item,
          )
          .toList(growable: false);
    } catch (failure) {
      if (revision == _revision) {
        error = failure is AppFailure
            ? failure.message
            : 'Unable to accept this SOS request.';
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        _accepting.remove(sosRequestId);
        notifyListeners();
      }
    }
  }

  void clearSession() {
    _revision++;
    requests = const [];
    loading = false;
    error = null;
    _accepting.clear();
    notifyListeners();
  }
}
