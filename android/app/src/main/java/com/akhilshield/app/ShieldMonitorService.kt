package com.akhilshield.app

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import androidx.core.app.NotificationCompat

class ShieldMonitorService : Service() {

    companion object {
        const val CHANNEL_ID = "akhil_shield_monitor"
        const val NOTIFICATION_ID = 1001
        const val ACTION_START = "com.akhilshield.app.ACTION_START"
        const val ACTION_STOP = "com.akhilshield.app.ACTION_STOP"
        const val ACTION_POSTURE_UPDATE = "com.akhilshield.app.POSTURE_UPDATE"

        @Volatile
        var isRunning: Boolean = false
            private set
    }

    private val handler = Handler(Looper.getMainLooper())
    private val checkRunnable = object : Runnable {
        override fun run() {
            val posture = DeviceSecurityInspector.inspect(applicationContext)
            updateNotification(posture)
            broadcastPosture(posture)
            handler.postDelayed(this, 30_000L)
        }
    }

    override fun onCreate() {
        super.onCreate()
        createNotificationChannel()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            isRunning = false
            handler.removeCallbacks(checkRunnable)
            stopForeground(STOP_FOREGROUND_REMOVE)
            stopSelf()
            return START_NOT_STICKY
        }

        isRunning = true
        val initial = DeviceSecurityInspector.inspect(applicationContext)
        startForeground(NOTIFICATION_ID, buildNotification(initial))
        handler.removeCallbacks(checkRunnable)
        handler.post(checkRunnable)
        return START_STICKY
    }

    override fun onDestroy() {
        isRunning = false
        handler.removeCallbacks(checkRunnable)
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun broadcastPosture(posture: AndroidSecurityPosture) {
        val intent = Intent(ACTION_POSTURE_UPDATE).apply {
            setPackage(packageName)
            putExtra("overall", posture.overallStatus)
            putExtra("lockSecure", posture.deviceLockSecure)
            putExtra("adbEnabled", posture.adbEnabled)
            putExtra("vpnActive", posture.vpnActive)
            putExtra("releaseBuild", posture.releaseBuild)
        }
        sendBroadcast(intent)
    }

    private fun updateNotification(posture: AndroidSecurityPosture) {
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.notify(NOTIFICATION_ID, buildNotification(posture))
    }

    private fun buildNotification(posture: AndroidSecurityPosture): Notification {
        val launchIntent = Intent(this, MainActivity::class.java)
        val pending = PendingIntent.getActivity(
            this,
            0,
            launchIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val text = "Local posture monitor active • ${posture.overallStatus}"
        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle("Akhil Shield Active")
            .setContentText(text)
            .setSmallIcon(android.R.drawable.ic_lock_lock)
            .setOngoing(true)
            .setContentIntent(pending)
            .build()
    }

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                CHANNEL_ID,
                "Akhil Shield posture monitor",
                NotificationManager.IMPORTANCE_LOW
            )
            val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            nm.createNotificationChannel(channel)
        }
    }
}
