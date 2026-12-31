package com.antreaskouloumis.vitagrade

import kotlin.math.PI
import kotlin.math.asin
import kotlin.math.cos
import kotlin.math.sin

/** Where the bubbles go around the hub: a full circle in the open, a half one at the side of the screen, less in a corner. */
object Ring {
    class Spot(val x: Float, val y: Float)

    private const val TURN = 2 * PI
    private const val PARTS = 720

    /**
     * Places [count] bubbles around ([x], [y]), at least [gap] apart and all inside the given limits, on the smallest
     * circle from [near] on that has room for them. A screen too low for that, a phone on its side, gets a second circle
     * around the first. On one circle the first bubble is the highest.
     */
    fun spots(count: Int, x: Float, y: Float, left: Float, top: Float, right: Float, bottom: Float, gap: Float, near: Float): List<Spot> {
        if (count == 0) return emptyList()
        val far = (right - left) + (bottom - top)
        val inside = { sx: Double, sy: Double -> sx >= left && sx <= right && sy >= top && sy <= bottom }
        var radius = maxOf(near, gap / 2)
        var best = emptyList<Spot>()
        var room = 0
        var used = radius
        while (radius < far) {
            val step = 2 * asin((gap / 2 / radius).toDouble().coerceAtMost(1.0))
            val fits = BooleanArray(PARTS) { inside(x + radius * cos(it * TURN / PARTS), y + radius * sin(it * TURN / PARTS)) }
            val open = fits.all { it }
            // The longest stretch of the circle on the screen. It may run over the start, so it is searched twice around.
            var from = 0
            var parts = 0
            var run = 0
            if (!open) for (i in 0 until PARTS * 2) {
                run = if (fits[i % PARTS]) run + 1 else 0
                if (run > parts) { parts = run; from = i - run + 1 }
            }
            // Almost a full circle: its two ends keep their distance too
            val arc = ((parts - 1).coerceAtLeast(0) * TURN / PARTS).coerceAtMost(TURN - step)
            val holds = if (open) (TURN / step + 1e-6).toInt() else if (parts == 0) 0 else (arc / step + 1e-6).toInt() + 1
            if (holds > room) {
                room = holds
                used = radius
                val fill = minOf(count, holds)
                val apart = if (open) TURN / fill else if (fill == 1) 0.0 else minOf(arc / (fill - 1), step * WIDE)
                val start = if (open) -PI / 2 else from * TURN / PARTS + ((parts - 1) * TURN / PARTS - apart * (fill - 1)) / 2
                best = List(fill) { Spot((x + radius * cos(start + it * apart)).toFloat(), (y + radius * sin(start + it * apart)).toFloat()) }
                if (!open && best.first().y > best.last().y) best = best.reversed()
            }
            if (room >= count) return best
            radius += gap / 12
        }
        if (best.isEmpty()) return best
        return best + spots(count - best.size, x, y, left, top, right, bottom, gap, used + gap)
    }

    /** Few bubbles stay together instead of spreading over the whole half circle. */
    private const val WIDE = 1.3
}
