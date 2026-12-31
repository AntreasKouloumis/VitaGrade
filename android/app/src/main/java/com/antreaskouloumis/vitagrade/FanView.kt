package com.antreaskouloumis.vitagrade

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.view.HapticFeedbackConstants
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.animation.AccelerateInterpolator
import android.view.animation.DecelerateInterpolator
import android.view.animation.OvershootInterpolator
import android.widget.FrameLayout
import android.widget.ImageView
import kotlin.math.hypot

/**
 * The bubbles around the hub, over the whole screen. They spring out of the hub and go back into it. A tap opens an app,
 * holding one that listens talks into it, and a tap beside them closes the fan.
 */
@SuppressLint("ViewConstructor") // only made in code
class FanView(context: Context, private val size: Int, private val pick: (App, Boolean) -> Unit, private val hush: (App) -> Unit, private val away: () -> Unit) : FrameLayout(context) {
    private val unit = resources.displayMetrics.density
    private val shade = View(context).apply { setBackgroundColor(Color.BLACK); alpha = 0f }
    private val balls = mutableMapOf<App, ImageView>()
    private var hubX = 0f
    private var hubY = 0f

    /** The app that is held to talk. */
    private var talking: App? = null

    init {
        addView(shade, LayoutParams(LayoutParams.MATCH_PARENT, LayoutParams.MATCH_PARENT))
        shade.setOnClickListener { away() }
    }

    /** Springs the bubbles out of the hub, whose middle is at ([x], [y]). The top and bottom of the screen stay free. */
    fun open(x: Float, y: Float) {
        hubX = x
        hubY = y
        shade.animate().alpha(0.45f).setDuration(180).withEndAction(null).start()
        balls.values.forEach { removeView(it) }
        balls.clear()
        draw()
    }

    /** Shows what changed. An app that turns up late still gets its place. */
    fun draw() {
        val apps = Apps.here
        val fresh = apps.any { it !in balls } || balls.keys.any { it !in apps }
        if (fresh) {
            val edge = 29 * unit
            val spots = Ring.spots(apps.size, hubX, hubY, edge, 69 * unit, width - edge, height - 85 * unit, 58 * unit, 84 * unit)
            for (gone in balls.keys - apps.toSet()) removeView(balls.remove(gone))
            for ((i, app) in apps.withIndex()) {
                val spot = spots.getOrNull(i) ?: break
                val old = balls[app]
                val ball = old ?: ball(app).also { balls[app] = it; addView(it, LayoutParams(size, size)) }
                if (old == null) { ball.translationX = hubX - size / 2f; ball.translationY = hubY - size / 2f; ball.scaleX = 0.3f; ball.scaleY = 0.3f; ball.alpha = 0f }
                ball.animate().translationX(spot.x - size / 2f).translationY(spot.y - size / 2f).scaleX(1f).scaleY(1f).alpha(1f)
                    .setStartDelay(i * 16L).setDuration(320).setInterpolator(OvershootInterpolator(1.4f)).withEndAction(null).start()
            }
        }
        for ((app, ball) in balls) app.look?.let { ball.setImageBitmap(it.picture); ball.contentDescription = it.words }
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (event.keyCode != KeyEvent.KEYCODE_BACK) return super.dispatchKeyEvent(event)
        if (event.action == KeyEvent.ACTION_UP) away()
        return true
    }

    /** Back into the hub. */
    fun close(then: () -> Unit) {
        shade.animate().alpha(0f).setDuration(140).withEndAction(then).start()
        for (ball in balls.values) ball.animate().translationX(hubX - size / 2f).translationY(hubY - size / 2f).scaleX(0.3f).scaleY(0.3f).alpha(0f)
            .setStartDelay(0).setDuration(130).setInterpolator(AccelerateInterpolator()).start()
    }

    /** The held bubble stays under the finger while its panel comes up below. */
    private fun talk(app: App) {
        talking = app
        shade.animate().alpha(0f).setDuration(140).withEndAction(null).start()
        for ((other, ball) in balls) if (other != app) ball.animate().alpha(0f).scaleX(0f).scaleY(0f).setStartDelay(0).setDuration(130).start()
        pick(app, true)
    }

    @SuppressLint("ClickableViewAccessibility") // the listener calls performClick
    private fun ball(app: App) = ImageView(context).apply {
        setOnClickListener { performHapticFeedback(HapticFeedbackConstants.CONTEXT_CLICK); pick(app, false) }
        setOnTouchListener(Touch(app))
    }

    private inner class Touch(private val app: App) : OnTouchListener {
        private val slop = ViewConfiguration.get(context).scaledTouchSlop
        private var downX = 0f
        private var downY = 0f
        private var off = false
        private var hold: Runnable? = null

        override fun onTouch(view: View, e: MotionEvent): Boolean {
            when (e.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downX = e.rawX; downY = e.rawY; off = false
                    size(view, 0.88f)
                    if (app.look?.talks == true) hold = Runnable {
                        view.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                        size(view, 1.15f)
                        talk(app)
                    }.also { view.postDelayed(it, HOLD) }
                }
                MotionEvent.ACTION_MOVE -> if (talking == null && !off && hypot(e.rawX - downX, e.rawY - downY) > slop * 2) { off = true; end(view) }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    end(view)
                    if (talking != null) { talking = null; hush(app) }
                    else if (!off && e.actionMasked == MotionEvent.ACTION_UP) view.performClick()
                }
            }
            return true
        }

        private fun end(view: View) { hold?.let { view.removeCallbacks(it) }; hold = null; size(view, 1f) }

        private fun size(view: View, to: Float) = view.animate().scaleX(to).scaleY(to).setStartDelay(0).setDuration(90).setInterpolator(DecelerateInterpolator()).start()
    }

    private companion object {
        /** Milliseconds before a press counts as talking, the same as on the apps' own bubbles. */
        const val HOLD = 300L
    }
}
