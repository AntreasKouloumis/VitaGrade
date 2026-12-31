package com.antreaskouloumis.vitagrade

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.content.res.ColorStateList
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.view.Gravity
import android.view.View
import android.view.WindowInsets
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast

/** The hub's only screen: the switch for the bubble, and the apps it found. */
class MainActivity : Activity() {
    private lateinit var switch: Switch
    private lateinit var list: LinearLayout
    private var askedOverlay = false
    private val changed = { draw() }

    override fun onCreate(state: Bundle?) {
        super.onCreate(state)
        val page = column().apply { setPadding(dp(20), dp(28), dp(20), dp(28)) }
        page.addView(ImageView(this).apply { setImageResource(R.drawable.icon) }, LinearLayout.LayoutParams(dp(88), dp(88)).apply { gravity = Gravity.CENTER_HORIZONTAL })
        page.addView(text(getString(R.string.app_name), 26f, R.color.bone, true).apply { gravity = Gravity.CENTER; setPadding(0, dp(12), 0, 0) })
        page.addView(text(getString(R.string.motto), 15f, R.color.ash).apply { gravity = Gravity.CENTER; setPadding(0, dp(2), 0, dp(24)) })

        val row = card()
        val words = column()
        words.addView(text(getString(R.string.hub), 17f, R.color.bone, true))
        words.addView(text(getString(R.string.hub_about), 14f, R.color.ash))
        row.addView(words, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
        switch = Switch(this).apply { isClickable = false; isFocusable = false }
        row.addView(switch)
        row.contentDescription = getString(R.string.hub)
        row.setOnClickListener { turnBubble(!on()) }
        page.addView(row, wide())

        list = column()
        page.addView(list, wide())
        val frame = ScrollView(this).apply { isFillViewport = true; addView(page) }
        setContentView(frame)
        keepClearOfBars(frame)
    }

    override fun onStart() {
        super.onStart()
        Store.screens++
        Apps.listen(changed)
        Apps.join(this, on())
        BubbleService.refresh()
        draw()
    }

    override fun onResume() {
        super.onResume()
        if (askedOverlay) {
            askedOverlay = false
            if (Settings.canDrawOverlays(this)) turnBubble(true)
        } else BubbleService.start(this)
    }

    override fun onStop() {
        Store.screens--
        Apps.forget(changed)
        BubbleService.refresh()
        super.onStop()
    }

    private fun on() = Store.has(this, "bubble") && Settings.canDrawOverlays(this)

    private fun turnBubble(on: Boolean) {
        Store.set(this, "bubble", on)
        if (!on) { stopService(Intent(this, BubbleService::class.java)); Apps.join(this, false) }
        else if (Settings.canDrawOverlays(this)) {
            BubbleService.start(this)
            // The bubble works without it, but its notification is also where it turns off
            if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED)
                requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
        } else {
            askedOverlay = true
            startActivity(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:$packageName")))
        }
        draw()
    }

    // A running service shows its notification only when it is posted again
    override fun onRequestPermissionsResult(code: Int, names: Array<String>, results: IntArray) = BubbleService.start(this)

    private fun draw() {
        switch.isChecked = on()
        list.removeAllViews()
        val apps = Apps.here
        val old = Apps.all.filter { it.old }
        if (apps.isEmpty() && old.isEmpty()) list.addView(text(getString(R.string.none), 15f, R.color.ash).apply { gravity = Gravity.CENTER; setPadding(dp(12), dp(28), dp(12), 0) })
        for (app in apps) {
            val look = app.look ?: continue
            val row = card()
            row.addView(ImageView(this).apply { setImageBitmap(look.picture) }, LinearLayout.LayoutParams(dp(64), dp(64)).apply { marginEnd = dp(10) })
            val words = column()
            words.addView(text(app.name, 17f, R.color.bone, true))
            // Every app starts its words with its own name
            val news = look.words.removePrefix(app.name).removePrefix(": ")
            if (news != "") words.addView(text(news, 14f, R.color.ash))
            row.addView(words, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
            row.setOnClickListener { app.open(this, false) { Toast.makeText(this, getString(R.string.open_failed, app.name), Toast.LENGTH_LONG).show() } }
            list.addView(row, wide())
        }
        for (app in old) {
            val row = card()
            row.addView(ImageView(this).apply { setImageDrawable(app.icon(this@MainActivity)); alpha = 0.5f; setPadding(dp(10), dp(10), dp(10), dp(10)) }, LinearLayout.LayoutParams(dp(64), dp(64)).apply { marginEnd = dp(10) })
            val words = column()
            words.addView(text(app.name, 17f, R.color.ash, true))
            words.addView(text(getString(R.string.old), 14f, R.color.ash))
            row.addView(words, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
            list.addView(row, wide())
        }
    }

    // ---------- small helpers ----------

    private fun column() = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }

    private fun card() = LinearLayout(this).apply {
        gravity = Gravity.CENTER_VERTICAL
        minimumHeight = dp(76)
        setPadding(dp(12), dp(6), dp(16), dp(6))
        val shape = GradientDrawable().apply { setColor(getColor(R.color.paper)); cornerRadius = dp(18).toFloat() }
        background = RippleDrawable(ColorStateList.valueOf(getColor(R.color.ember)), shape, null)
    }

    private fun wide() = LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply { topMargin = dp(8) }

    private fun text(words: String, size: Float, color: Int, bold: Boolean = false) = TextView(this).apply {
        text = words
        textSize = size
        setTextColor(getColor(color))
        if (bold) typeface = Typeface.DEFAULT_BOLD
    }

    private fun keepClearOfBars(frame: View) {
        if (Build.VERSION.SDK_INT < 30) return
        window.setDecorFitsSystemWindows(false)
        frame.setOnApplyWindowInsetsListener { v, insets ->
            val bars = insets.getInsets(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
            v.setPadding(bars.left, bars.top, bars.right, bars.bottom)
            WindowInsets.CONSUMED
        }
    }

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}
