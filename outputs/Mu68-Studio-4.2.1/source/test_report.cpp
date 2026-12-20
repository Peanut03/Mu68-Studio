// Offline: requires only MinGW's type declarations. No device APIs are called.
// g++ -std=c++11 -Wall -Wextra -Werror -O2 test_report.cpp -o test-report.exe
// g++ -std=c++17 -DTEST_STICKS -I../../../outputs/Mu68VgnStudio -O2 test_report.cpp -o test-map.exe
#include "XInputReport.h"
#ifdef TEST_STICKS
#include "PadMapping.h"
#endif
#define WIN32_LEAN_AND_MEAN
#ifndef NOMINMAX
#define NOMINMAX 1
#endif
#include <windows.h>
#include <xinput.h>
#include <assert.h>
#include <stdio.h>
#include <string.h>

static_assert(sizeof(XINPUT_GAMEPAD) == 12, "Check Windows gamepad field layout");

static XINPUT_GAMEPAD sample(uint32_t buttons, int hat, bool lt, bool rt,
                            float lx=0, float ly=0, float rx=0, float ry=0) {
  uint8_t buf[22];
  memset(buf, 0xa5, sizeof buf);
  uint8_t *p = buf + 1;  // Force an unaligned buffer and check its bounds.
  compat::encode(p, buttons, hat, lt, rt, lx, ly, rx, ry);
  assert(buf[0] == 0xa5 && buf[21] == 0xa5 && p[0] == 0 && p[1] == 20);
  for (int i = 14; i < 20; ++i) assert(p[i] == 0);
  XINPUT_GAMEPAD result;
  memcpy(&result, p + 2, sizeof result);
  return result;
}

static void testButtons() {
  const WORD keys[] = {
    XINPUT_GAMEPAD_A, XINPUT_GAMEPAD_B, XINPUT_GAMEPAD_X, XINPUT_GAMEPAD_Y,
    XINPUT_GAMEPAD_LEFT_SHOULDER, XINPUT_GAMEPAD_RIGHT_SHOULDER,
    XINPUT_GAMEPAD_BACK, XINPUT_GAMEPAD_START,
    XINPUT_GAMEPAD_LEFT_THUMB, XINPUT_GAMEPAD_RIGHT_THUMB
  };
  const WORD u = XINPUT_GAMEPAD_DPAD_UP, r = XINPUT_GAMEPAD_DPAD_RIGHT;
  const WORD d = XINPUT_GAMEPAD_DPAD_DOWN, l = XINPUT_GAMEPAD_DPAD_LEFT;
  const WORD directions[] = {u, u|r, r, d|r, d, d|l, l, u|l, 0};
  unsigned count = 0;
  for (unsigned mask = 0; mask < 1024; ++mask) {
    WORD expected = 0;
    for (int k = 0; k < 10; ++k) if (mask & (1u << k)) expected |= keys[k];
    for (int dir = 0; dir <= 8; ++dir) {
      for (int triggers = 0; triggers < 4; ++triggers) {
        const XINPUT_GAMEPAD g = sample(mask, dir == 8 ? -1 : dir*45,
                                        (triggers & 1) != 0, (triggers & 2) != 0);
        assert(g.wButtons == (expected | directions[dir]));
        assert(g.bLeftTrigger == ((triggers & 1) ? 255 : 0));
        assert(g.bRightTrigger == ((triggers & 2) ? 255 : 0));
        assert(!g.sThumbLX && !g.sThumbLY && !g.sThumbRX && !g.sThumbRY);
        ++count;
      }
    }
  }
  for (int bit = 10; bit < 32; ++bit)
    assert(sample(1u << bit, -1, false, false).wButtons == 0);
  for (int h = -360; h <= 720; ++h)
    if (h < 0 || h > 315 || h % 45)
      assert(sample(0xfffffc00u, h, false, false).wButtons == 0);
  printf("PASS %u button, hat and trigger combinations. Extension keys ignored.\n", count);
}

static void testAxes() {
  for (int i = -32768; i <= 32767; ++i) {
    const float value = i / (i < 0 ? 32768.0f : 32767.0f);
    const XINPUT_GAMEPAD g = sample(0, -1, false, false, value, -value, value, -value);
    assert(g.sThumbLX == i && g.sThumbLY == i && g.sThumbRX == i && g.sThumbRY == i);
  }
  const XINPUT_GAMEPAD m = sample(0, -1, false, false, 0.25f, 0.5f, -0.75f, -0.125f);
  assert(m.sThumbLX == 8192 && m.sThumbLY == -16384 && m.sThumbRX == -24576 && m.sThumbRY == 4096);
  const XINPUT_GAMEPAD e = sample(0, -1, false, false, -1.1f, -2.0f, 1.1f, 2.0f);
  assert(e.sThumbLX == -32768 && e.sThumbLY == 32767 && e.sThumbRX == 32767 && e.sThumbRY == -32768);
  puts("PASS 65536 axis levels x 4, independent axis positions, saturation and center.");
}

#ifdef TEST_STICKS
static void testMapping() {
  sticks::Mapper mapper;
  sticks::Config cfg = sticks::defaults;
  cfg.map[0][11] = 0;    // H disabled.
  cfg.map[0][109] = 38;  // Right Alt to D-pad left.
  sticks::Engine engine;
  assert(engine.configure(cfg));
  bool held[128] = {};
  sticks::Travel t;
  t.online = true;
  auto frame = [&](int dx = 0, int dy = 0) {
    const sticks::PadState p = mapper.read(cfg, false, held, 0, 0, t);
    engine.step(p.rawLeft, dx, dy, sticks::frameUs);
    return sample(p.buttons, p.hat, p.lt, p.rt, engine.left.x, engine.left.y,
                  engine.right.x, engine.right.y);
  };
  held[11] = true;
  assert(frame().wButtons == 0);
  held[109] = true;
  assert(frame().wButtons == XINPUT_GAMEPAD_DPAD_LEFT);
  held[109] = false;
  assert(frame().wButtons == 0);
  held[11] = false;
  held[9] = true; assert(frame().wButtons == XINPUT_GAMEPAD_X);
  held[21] = true; assert(frame().wButtons == XINPUT_GAMEPAD_X);
  held[9] = false; assert(frame().wButtons == XINPUT_GAMEPAD_X);
  held[21] = false; assert(frame().wButtons == 0);
  const int signX[] = {0, -1, 0, 1}, signY[] = {1, 0, -1, 0};
  for (int key = 0; key < 4; ++key) {
    for (int depth = 0; depth <= 40; ++depth) {
      t.raw[key] = uint8_t(depth);
      const XINPUT_GAMEPAD g = frame();
      const int pos = (32767 * depth + 20) / 40;
      const int neg = -(32768 * depth + 20) / 40;
      assert(g.sThumbLX == (signX[key] < 0 ? neg : signX[key]*pos));
      assert(g.sThumbLY == (signY[key] < 0 ? neg : signY[key]*pos));
    }
    t.raw[key] = 0;
    const XINPUT_GAMEPAD idle = frame();
    assert(idle.sThumbLX == 0 && idle.sThumbLY == 0);
  }
  assert(frame(50, 0).sThumbRX == 32767);
  assert(frame(-50, 0).sThumbRX == -32768);
  assert(frame(0, 50).sThumbRY == -32768);
  assert(frame(0, -50).sThumbRY == 32767);
  const XINPUT_GAMEPAD stop = frame();
  assert(stop.sThumbRX == 0 && stop.sThumbRY == 0);
  puts("PASS STICKS3 integration: F/R, H, Right Alt, WASD 4 x 41 levels and mouse.");
}
#endif

int main() {
  testButtons();
  testAxes();
#ifdef TEST_STICKS
  testMapping();
#endif
}
