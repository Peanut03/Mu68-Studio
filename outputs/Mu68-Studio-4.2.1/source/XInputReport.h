#pragma once

#include <stdint.h>

namespace compat {
namespace detail {

// Sticks use down-positive Y internally. Apply the sign change before
// quantizing, so the full negative endpoint is always exactly -32768.
inline void writeAxis(uint8_t *dst, float value) {
  int32_t count = 0;
  if (value >= 1.0f) count = 32767;
  else if (value <= -1.0f) count = -32768;
  else if (value > 0.0f) count = int32_t(value * 32767.0f + 0.5f);
  else if (value < 0.0f) count = int32_t(value * 32768.0f - 0.5f);
  const uint16_t bits = uint16_t(count);
  dst[0] = uint8_t(bits);
  dst[1] = uint8_t(bits >> 8);
}

inline uint8_t directionBits(int hat) {
  // The firmware reports clockwise degrees from up and -1 for neutral.
  static constexpr uint8_t directions[] = {1, 9, 8, 10, 2, 6, 4, 5};
  if (hat < 0 || hat > 315 || hat % 45 != 0) return 0;
  return directions[hat / 45];
}

}  // namespace detail

// Input: PadState buttons 1..10, hat, independent trigger states, and the
// normalized axes from Engine. Extra buttons 11..32 have no standard slots.
// Output: a complete 20-byte wired controller report, including its header.
inline void encode(uint8_t out[20], uint32_t buttons, int hat, bool lt, bool rt,
                   float lx, float ly, float rx, float ry) {
  out[0] = 0;
  out[1] = 20;
  out[2] = uint8_t(detail::directionBits(hat) |
                   ((buttons & 0x080u) >> 3) |   // Menu -> Start
                   ((buttons & 0x040u) >> 1) |   // View -> Back
                   ((buttons & 0x300u) >> 2));   // LS, RS
  out[3] = uint8_t(((buttons & 0x030u) >> 4) |   // LB, RB
                   ((buttons & 0x00fu) << 4));   // A, B, X, Y
  out[4] = lt ? 255 : 0;
  out[5] = rt ? 255 : 0;
  detail::writeAxis(out + 6, lx);
  detail::writeAxis(out + 8, -ly);
  detail::writeAxis(out + 10, rx);
  detail::writeAxis(out + 12, -ry);
  for (unsigned i = 14; i < 20; ++i) out[i] = 0;
}

}  // namespace compat
