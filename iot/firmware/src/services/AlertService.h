#pragma once

namespace AlertService {
void begin();
bool isPending();
bool start();
void cancel();
bool takeCompleted();
}
