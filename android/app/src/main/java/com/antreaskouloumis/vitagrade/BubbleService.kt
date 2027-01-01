package com.antreaskouloumis.vitagrade

import android.animation.ValueAnimator
import android.annotation.SuppressLint
import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.ServiceInfo
import android.content.res.Configuration
import android.graphics.PixelFormat
import android.graphics.Rect
import android.os.Build
import android.os.IBinder
import android.provider.Settings
import android.view.Choreographer
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.MotionEvent
import android.view.VelocityTracker
import android.view.View
import android.view.ViewConfiguration
import android.view.ViewTreeObserver
import android.view.WindowManager
import android.view.animation.AnticipateInterpolator
import android.view.animation.DecelerateInterpolator
import android.view.animation.OvershootInterpolator
import android.widget.FrameLayout
import android.widget.Toast
import kotlin.math.abs
import kotlin.math.hypot

/**
 * The hub over other apps: the icon in a glass ball. A tap springs the bubbles of the installed apps out around it, a
 * drag or a throw moves it, and dropping it on the cross turns it off and gives every app its own bubble back.
 */
class BubbleService : Service() {
    private val windows by lazy { getSystemService(WindowManager::class.java) }
    private val prefs by lazy { getSharedPreferences("place", Context.MODE_PRIVATE) }
    private var bubble: View? = null
    private var ball: View? = null
    private var face: View? = null
    private var fan: FanView? = null
    private var fanOpen = false
    private var shown = false
    private var cross: CrossView? = null
    private var leaving = false
    private val place = overlay(SIZE + 2 * ROOM).apply { gravity = Gravity.TOP or Gravity.START }

    // Takes the keys while it is open, so Back closes it
    private val fanPlace = overlay(0).apply { gravity = Gravity.TOP or Gravity.START; flags = flags and WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE.inv() }

    // Touchable, because Android makes a window that lets touches through 20% transparent. It only shows during a drag.
    private val crossPlace = overlay(CROSS_WINDOW).apply { gravity = Gravity.TOP or Gravity.START }

    private val changed = { draw(); if (fanOpen) fan?.draw() }

    // Whoever looks at the fan for longer gets fresh numbers from the PC. A quick pick wakes only the app it opens.
    private val wake = Runnable { if (fanOpen) Apps.here.forEach { it.wake(this) } }

    // Android sends the first one every minute while the screen is on
    private val minute = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) {
            if (intent.action == Intent.ACTION_SCREEN_OFF) return fold()
            // An app that ended with its panel open cannot say so any more
            Apps.all.forEach { if (it.look?.seen == true) it.refresh(this@BubbleService) }
        }
    }

    // An app was installed, updated or removed
    private val packages = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) {
            if (intent.data?.schemeSpecificPart.orEmpty().startsWith("com.antreaskouloumis.")) Apps.join(this@BubbleService, true)
        }
    }

    // The Home button and the list of open apps
    private val homeButton = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) = fold()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        running = this
        Apps.listen(changed)
        registerReceiver(minute, IntentFilter(Intent.ACTION_TIME_TICK).apply { addAction(Intent.ACTION_SCREEN_OFF) })
        val system = IntentFilter(Intent.ACTION_CLOSE_SYSTEM_DIALOGS)
        if (Build.VERSION.SDK_INT >= 33) registerReceiver(homeButton, system, RECEIVER_EXPORTED) else registerReceiver(homeButton, system)
        registerReceiver(packages, IntentFilter(Intent.ACTION_PACKAGE_ADDED).apply { addAction(Intent.ACTION_PACKAGE_REMOVED); addAction(Intent.ACTION_PACKAGE_REPLACED); addDataScheme("package") })
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (Build.VERSION.SDK_INT >= 34) startForeground(Notice.BUBBLE_ID, Notice.bubble(this), ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE)
        else startForeground(Notice.BUBBLE_ID, Notice.bubble(this))
        if (intent?.action == OFF) Store.set(this, "bubble", false)
        if (!Store.has(this, "bubble") || !Settings.canDrawOverlays(this)) {
            Apps.join(this, false)
            stopSelf()
            return START_NOT_STICKY
        }
        Apps.join(this, true)
        show()
        return START_STICKY
    }

    override fun onDestroy() {
        running = null
        Apps.forget(changed)
        bubble?.removeCallbacks(wake)
        Apps.all.forEach { it.rest(applicationContext) }
        glide.stop()
        unregisterReceiver(minute)
        unregisterReceiver(homeButton)
        unregisterReceiver(packages)
        fan?.let { windows.removeView(it) }
        fan = null
        bubble?.let { windows.removeView(it) }
        bubble = null
        cross?.let { windows.removeView(it) }
        cross = null
        super.onDestroy()
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        fold()
        settle()
    }

    // ---------- the fan ----------

    private fun draw() {
        val view = bubble ?: return
        if (leaving) return
        // An open panel or the hub's own screen does not need the bubble on top of it
        val wanted = Store.screens == 0 && !Apps.seen
        if (wanted == shown) return
        shown = wanted
        if (wanted) popIn() else popOut { view.visibility = View.GONE }
    }

    private fun unfold() {
        val view = fan ?: return
        val hub = bubble ?: return
        if (Apps.here.isEmpty()) return startActivity(Intent(this, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        fanOpen = true
        glide.stop()
        val screen = screen()
        fanPlace.width = screen.width()
        fanPlace.height = screen.height()
        windows.updateViewLayout(view, fanPlace)
        view.visibility = View.VISIBLE
        // Both windows measured on the screen, because a camera hole can push one of them down
        view.doOnceLaidOut {
            if (!fanOpen) return@doOnceLaidOut
            val mine = IntArray(2).also { view.getLocationOnScreen(it) }
            val its = IntArray(2).also { hub.getLocationOnScreen(it) }
            view.open(its[0] - mine[0] + hub.width / 2f, its[1] - mine[1] + hub.height / 2f)
        }
        bubble?.postDelayed(wake, LOOKING)
    }

    private fun fold() {
        if (!fanOpen) return
        fanOpen = false
        bubble?.removeCallbacks(wake)
        fan?.let { it.close { if (!fanOpen) it.visibility = View.GONE } }
        Apps.here.forEach { it.rest(applicationContext) }
    }

    private fun pick(app: App, talk: Boolean) {
        app.open(this, talk) { Toast.makeText(this, getString(R.string.open_failed, app.name), Toast.LENGTH_LONG).show() }
        // Held to talk, the fan stays until the finger lets go
        if (!talk) fold()
    }

    private fun View.doOnceLaidOut(then: () -> Unit) {
        requestLayout()
        viewTreeObserver.addOnGlobalLayoutListener(object : ViewTreeObserver.OnGlobalLayoutListener {
            override fun onGlobalLayout() { viewTreeObserver.removeOnGlobalLayoutListener(this); then() }
        })
    }

    // ---------- moving it, the same way as the bubbles of its sibling apps ----------

    @SuppressLint("ClickableViewAccessibility") // the listener calls performClick
    private fun show() {
        if (bubble != null) return draw()
        // The window is larger than the ball, so its shadow, its marks and its bounce are not cut off
        val view = FrameLayout(this)
        val all = FrameLayout(this)
        val inner = FrameLayout(this)
        inner.addView(LensView(this, dp(SIZE) / 2f))
        all.addView(inner)
        view.addView(all)
        view.visibility = View.GONE
        view.setOnClickListener { if (fanOpen) fold() else unfold() }
        view.contentDescription = getString(R.string.app_name)
        view.setOnTouchListener(Drag())
        bubble = view
        ball = all
        face = inner
        // Added first, so the bubble lies on top of them
        fan = FanView(this, dp(SIZE + 2 * ROOM), ::pick, { it.hush(this); fold() }, ::fold).also {
            it.visibility = View.GONE
            windows.addView(it, fanPlace)
        }
        cross = CrossView(this, getColor(R.color.ember), getColor(R.color.fire), getColor(R.color.bone)).also {
            it.visibility = View.GONE
            windows.addView(it, crossPlace)
        }
        windows.addView(view, place)
        settle()
        draw()
    }

    private fun popIn() {
        val view = bubble ?: return
        if (view.visibility != View.VISIBLE) {
            view.visibility = View.VISIBLE
            ball?.scaleX = 0.4f
            ball?.scaleY = 0.4f
        }
        // An empty end action also drops the one of a pop out that is still running
        scale(1f, 260, OvershootInterpolator(2.5f)) {}
    }

    private fun popOut(then: () -> Unit) = scale(0f, 110, DecelerateInterpolator(), then)

    private fun scale(to: Float, time: Long, curve: android.animation.TimeInterpolator, then: () -> Unit) {
        ball?.animate()?.scaleX(to)?.scaleY(to)?.setDuration(time)?.setInterpolator(curve)?.withEndAction(then)
    }

    /** Against the side it was dropped on, at the same relative height on any screen. */
    private fun settle() {
        glide.stop()
        val (x, y) = home()
        move(x, y)
    }

    private fun home(): Pair<Int, Int> {
        val screen = screen()
        val x = if (prefs.getBoolean("left", false)) dp(EDGE) else screen.width() - dp(SIZE + EDGE)
        return x to (prefs.getFloat("height", 0.425f) * screen.height()).toInt().coerceIn(dp(48), maxOf(dp(48), screen.height() - dp(SIZE + 64)))
    }

    // Where the ball is; its window starts a little before it
    private val ballX get() = place.x + dp(ROOM)
    private val ballY get() = place.y + dp(ROOM)

    private fun move(x: Int, y: Int) {
        place.x = x - dp(ROOM)
        place.y = y - dp(ROOM)
        bubble?.let { windows.updateViewLayout(it, place) }
    }

    /** Springs the bubble to a place, one step per frame. */
    private inner class Glide : Choreographer.FrameCallback {
        private val x = Spring()
        private val y = Spring()
        private var last = 0L
        var running = false
            private set

        fun to(toX: Int, toY: Int, speedX: Float? = null, speedY: Float? = null) {
            if (!ValueAnimator.areAnimatorsEnabled()) return move(toX, toY)
            if (!running) { x.at = ballX.toFloat(); y.at = ballY.toFloat(); x.speed = 0f; y.speed = 0f }
            speedX?.let { x.speed = it }
            speedY?.let { y.speed = it }
            x.target = toX.toFloat()
            y.target = toY.toFloat()
            if (running) return
            running = true
            last = System.nanoTime()
            Choreographer.getInstance().postFrameCallback(this)
        }

        fun stop() {
            running = false
            Choreographer.getInstance().removeFrameCallback(this)
        }

        override fun doFrame(now: Long) {
            if (!running) return
            val seconds = ((now - last) / 1e9f).coerceAtLeast(0f)
            last = maxOf(last, now)
            x.advance(seconds)
            y.advance(seconds)
            // A bounce may go a little over the edge, never out of sight
            val screen = screen()
            val over = dp(12).toFloat()
            x.keepIn(-over, screen.width() - dp(SIZE) + over)
            y.keepIn(0f, (screen.height() - dp(SIZE)).toFloat())
            move(Math.round(x.at), Math.round(y.at))
            if (x.resting && y.resting) running = false else Choreographer.getInstance().postFrameCallback(this)
        }
    }

    private val glide = Glide()

    private inner class Drag : View.OnTouchListener {
        private val slop = ViewConfiguration.get(this@BubbleService).scaledTouchSlop
        private var downX = 0f
        private var downY = 0f
        private var fromX = 0
        private var fromY = 0
        private var moving = false
        private var held = false
        private var speed: VelocityTracker? = null

        override fun onTouch(view: View, e: MotionEvent): Boolean {
            if (leaving) return true
            // Measured on the screen, because the view moves along with the finger
            if (e.actionMasked == MotionEvent.ACTION_DOWN) { speed?.recycle(); speed = VelocityTracker.obtain() }
            val onScreen = MotionEvent.obtain(e)
            onScreen.offsetLocation(e.rawX - e.x, e.rawY - e.y)
            speed?.addMovement(onScreen)
            onScreen.recycle()
            when (e.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    glide.stop()
                    downX = e.rawX; downY = e.rawY; fromX = ballX; fromY = ballY; moving = false; held = false
                    scale(0.88f, 70, DecelerateInterpolator()) {}
                }
                MotionEvent.ACTION_MOVE -> {
                    val dx = e.rawX - downX
                    val dy = e.rawY - downY
                    if (!moving && hypot(dx, dy) < slop) return true
                    if (!moving) { moving = true; fold(); showCross(); scale(1.06f, 160, OvershootInterpolator(2f)) {} }
                    follow(view, fromX + dx.toInt(), fromY + dy.toInt())
                }
                MotionEvent.ACTION_UP -> {
                    speed?.computeCurrentVelocity(1000, 8000f)
                    if (moving) drop(held, speed?.xVelocity ?: 0f, speed?.yVelocity ?: 0f)
                    else { popIn(); view.performClick() }
                    end()
                }
                MotionEvent.ACTION_CANCEL -> { hideCross(); popIn(); home().let { (x, y) -> glide.to(x, y) }; end() }
            }
            return true
        }

        private fun end() { speed?.recycle(); speed = null }

        /** Under the finger, or in the cross as long as the finger is near it. */
        private fun follow(view: View, x: Int, y: Int) {
            val near = onCross(x, y)
            crossAt().let { (cx, cy) -> cross?.follow((x + dp(SIZE) / 2 - cx).toFloat(), (y + dp(SIZE) / 2 - cy).toFloat(), near) }
            if (near != held) {
                held = near
                if (near) view.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS)
                scale(if (near) 0.8f else 1.06f, 160, OvershootInterpolator(2f)) {}
            }
            when {
                near -> crossAt().let { (cx, cy) -> glide.to(cx - dp(SIZE) / 2, cy - dp(SIZE) / 2) }
                // On its way back from the cross to the finger
                glide.running -> glide.to(x, y)
                else -> move(x, y)
            }
        }
    }

    private fun drop(off: Boolean, speedX: Float, speedY: Float) {
        if (off) {
            leaving = true
            Store.set(this, "bubble", false)
            Apps.join(this, false)
            cross?.swallow()
            scale(0f, 190, AnticipateInterpolator(1.5f)) {
                bubble?.performHapticFeedback(HapticFeedbackConstants.CONTEXT_CLICK)
                cross?.burst { stopSelf() } ?: stopSelf()
            }
            return
        }
        hideCross()
        // A throw lands where it was heading
        val screen = screen()
        prefs.edit()
            .putBoolean("left", ballX + dp(SIZE) / 2 + speedX * 0.15f < screen.width() / 2)
            .putFloat("height", ((ballY + speedY * 0.12f) / screen.height()).coerceIn(0f, 1f)).apply()
        popIn()
        val (x, y) = home()
        glide.to(x, y, speedX, speedY)
    }

    private fun showCross() {
        val view = cross ?: return
        val (x, y) = crossAt()
        crossPlace.x = x - dp(CROSS_WINDOW) / 2
        crossPlace.y = y - dp(CROSS_WINDOW) / 2
        windows.updateViewLayout(view, crossPlace)
        view.visibility = View.VISIBLE
        view.rise()
    }

    private fun hideCross() {
        val view = cross ?: return
        view.sink { view.visibility = View.GONE }
    }

    /** The middle of the cross. */
    private fun crossAt() = screen().let { it.width() / 2 to it.height() - dp(72) - dp(CROSS) / 2 }

    private fun onCross(x: Int, y: Int): Boolean {
        val (cx, cy) = crossAt()
        return abs(x + dp(SIZE) / 2 - cx) < dp(60) && abs(y + dp(SIZE) / 2 - cy) < dp(60)
    }

    // ---------- small helpers ----------

    private fun overlay(size: Int) = WindowManager.LayoutParams(
        dp(size), dp(size), WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
        WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS,
        PixelFormat.TRANSLUCENT
    )

    private fun screen(): Rect =
        if (Build.VERSION.SDK_INT >= 30) windows.maximumWindowMetrics.bounds
        else resources.displayMetrics.let { Rect(0, 0, it.widthPixels, it.heightPixels) }

    private fun dp(value: Int) = (value * android.content.res.Resources.getSystem().displayMetrics.density).toInt()

    companion object {
        const val OFF = "off"
        private const val SIZE = 42

        /** Milliseconds the fan is open before all its apps connect to the PC. */
        private const val LOOKING = 1200L
        private const val ROOM = 11
        private const val CROSS = 72
        private const val CROSS_WINDOW = 200
        private const val EDGE = 8
        private var running: BubbleService? = null

        /** Shows or hides the bubble after one of the hub's own screens opened or closed. */
        fun refresh() { running?.draw() }

        /** Shows the bubble when it is turned on and allowed. */
        fun start(context: Context) {
            if (Store.has(context, "bubble") && Settings.canDrawOverlays(context))
                context.startForegroundService(Intent(context, BubbleService::class.java))
        }
    }
}
