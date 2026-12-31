package com.antreaskouloumis.vitagrade

import android.app.ActivityOptions
import android.app.PendingIntent
import android.content.ContentProviderClient
import android.content.Context
import android.content.pm.PackageManager
import android.database.ContentObserver
import android.graphics.Bitmap
import android.graphics.drawable.Drawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.os.RemoteException
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors

/** What an app showed last: its bubble with the badge and the ring, what they say, and the key to its panel. */
class Look(val picture: Bitmap, val words: String, val seen: Boolean, val talks: Boolean, val open: PendingIntent)

/**
 * One app the hub can hold. All calls to it run one after the other on a thread of its own, because the first one may
 * have to start the app.
 */
class App(val name: String) {
    private val id = "com.antreaskouloumis.${name.lowercase()}"
    val uri: Uri = Uri.parse("content://$id.door")
    private val line: ExecutorService = Executors.newSingleThreadExecutor { Thread(it, name).apply { isDaemon = true } }

    /** Held while the fan is open, so Android keeps the app awake for its sync. */
    private var held: ContentProviderClient? = null
    private var observer: ContentObserver? = null

    /** Null while the app is not installed, or too old to know the hub. */
    var look: Look? = null
        private set

    /** Installed, but from before the hub, so it has no door to knock on. */
    var old = false
        private set

    private fun old(c: Context) = try {
        c.packageManager.getPackageInfo(id, 0)
        c.packageManager.resolveContentProvider("$id.door", 0) == null
    } catch (_: PackageManager.NameNotFoundException) { false }

    fun icon(c: Context): Drawable? = try { c.packageManager.getApplicationIcon(id) } catch (_: PackageManager.NameNotFoundException) { null }

    /** Finds the app, takes its bubble in, or gives it back, and then shows what it looks like. */
    fun join(c: Context, on: Boolean) = line.execute {
        val there = ask(c, if (on) "cover" else "uncover") != null
        if (there && observer == null) observer = object : ContentObserver(main) {
            override fun onChange(self: Boolean) = refresh(c)
        }.also { c.contentResolver.registerContentObserver(uri, true, it) }
        if (!there) observer?.let { c.contentResolver.unregisterContentObserver(it); observer = null }
        read(c)
    }

    fun refresh(c: Context) = line.execute { read(c) }

    private fun read(c: Context) {
        val answer = ask(c, "look")
        val next = answer?.let {
            it.classLoader = App::class.java.classLoader
            @Suppress("DEPRECATION")
            val picture = it.getParcelable<Bitmap>("picture")
            @Suppress("DEPRECATION")
            val open = it.getParcelable<PendingIntent>("open")
            if (picture == null || open == null) null else Look(picture, it.getString("words", name), it.getBoolean("seen"), it.getBoolean("talks"), open)
        }
        val early = next == null && old(c)
        main.post { look = next; old = early; Apps.changed() }
    }

    fun wake(c: Context) = line.execute {
        if (held == null) held = c.contentResolver.acquireUnstableContentProviderClient(uri)
        ask(c, "wake")
        read(c)
    }

    fun rest(c: Context) = line.execute {
        if (held != null) ask(c, "rest")
        held?.close()
        held = null
    }

    /** Opens the panel over whatever is on the screen, the same as a tap on the app's own bubble. */
    fun open(c: Context, talk: Boolean, failed: () -> Unit) = line.execute {
        // The app has to know that it is held to talk before its panel comes up
        if (talk) ask(c, "talk")
        val options = ActivityOptions.makeCustomAnimation(c, android.R.anim.fade_in, 0)
        if (Build.VERSION.SDK_INT >= 34) @Suppress("DEPRECATION") options.setPendingIntentBackgroundActivityStartMode(ActivityOptions.MODE_BACKGROUND_ACTIVITY_START_ALLOWED)
        // An app that was updated or stopped since makes its key again
        val key = look?.open
        if (!send(c, key, options.toBundle())) {
            @Suppress("DEPRECATION")
            val fresh = ask(c, "look")?.getParcelable<PendingIntent>("open")
            if (!send(c, fresh, options.toBundle())) main.post(failed)
        }
    }

    private fun send(c: Context, key: PendingIntent?, options: Bundle): Boolean = try {
        key?.send(c, 0, null, null, null, null, options)
        key != null
    } catch (_: PendingIntent.CanceledException) { false }

    fun hush(c: Context) = line.execute { ask(c, "hush") }

    /** Null when nobody answers: the app is gone, too old, signed by someone else, or it ended during the call. */
    private fun ask(c: Context, what: String): Bundle? = try {
        c.contentResolver.acquireUnstableContentProviderClient(uri)?.use { it.call(what, null, null) }
    } catch (_: RemoteException) { null } catch (_: RuntimeException) { null }

    private companion object { val main = Handler(Looper.getMainLooper()) }
}

object Apps {
    val all = listOf("HabitHell", "TaskTuxedo", "GammaGains", "EyeballEats", "DuckyDraft", "SumSaver", "WiseSnack", "BunkerBugle").map { App(it) }

    /** The ones on this phone, in the order of the list above. */
    val here get() = all.filter { it.look != null }

    /** One of their screens is in view, so the hub steps aside. */
    val seen get() = all.any { it.look?.seen == true }

    private val listeners = mutableSetOf<() -> Unit>()
    fun listen(listener: () -> Unit) { listeners += listener }
    fun forget(listener: () -> Unit) { listeners -= listener }
    fun changed() = listeners.toList().forEach { it() }

    /** Finds out which apps are here, and tells them whether the hub holds their bubbles. */
    fun join(c: Context, on: Boolean) = all.forEach { it.join(c.applicationContext, on) }
}
