package com.antreaskouloumis.vitagrade

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.math.hypot

class RingTest {
    private val wide = 411f
    private val high = 914f
    private fun ring(count: Int, x: Float, y: Float, w: Float = wide, h: Float = high) = Ring.spots(count, x, y, 29f, 69f, w - 29, h - 85, 58f, 84f)

    @Test fun everyBubbleIsOnTheScreenAndClearOfTheOthers() {
        for ((w, h) in listOf(wide to high, 360f to 640f, 914f to 411f)) for (count in 1..8) for (x in listOf(29f, w / 2, w - 29f)) {
            var y = 69f
            while (y <= h - 85) {
                val spots = ring(count, x, y, w, h)
                val where = "$count at $x $y of $w $h"
                assertEquals(where, count, spots.size)
                for (s in spots) {
                    assertTrue(where, s.x in 28.9f..w - 28.9f && s.y in 68.9f..h - 84.9f)
                    assertTrue(where, hypot(s.x - x, s.y - y) >= 57.9f)
                }
                for (i in spots.indices) for (j in 0 until i) assertTrue(where, hypot(spots[i].x - spots[j].x, spots[i].y - spots[j].y) >= 57.5f)
                y += 40
            }
        }
    }

    @Test fun atTheSideItIsAHalfCircleFromTopToBottom() {
        for (x in listOf(29f, wide - 29f)) {
            val spots = ring(8, x, 450f)
            assertEquals(spots.map { it.y }.sorted(), spots.map { it.y })
            // As far above the hub as below it
            assertEquals(450f, (spots.first().y + spots.last().y) / 2, 2f)
        }
    }

    @Test fun inTheOpenItIsAFullCircle() {
        val spots = ring(4, 205f, 450f)
        assertEquals(450f - 84, spots[0].y, 0.1f)
        assertEquals(205f, spots[0].x, 0.1f)
        assertEquals(450f + 84, spots[2].y, 0.1f)
    }

    @Test fun fewStayTogetherAndNoneNeedsNoPlace() {
        val two = ring(2, 29f, 450f)
        assertTrue(hypot(two[0].x - two[1].x, two[0].y - two[1].y) < 80)
        assertTrue(ring(0, 29f, 450f).isEmpty())
    }
}
