package com.akhilshield.app

import android.Manifest
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.view.WindowManager
import android.widget.Button
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat

class MainActivity : AppCompatActivity() {

    private lateinit var statusValue: TextView
    private lateinit var serviceStateValue: TextView
    private lateinit var detailsValue: TextView
    private lateinit var btnSecure: Button

    private val postureReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context?, intent: Intent?) {
            renderCurrentPosture()
        }
    }

    private val notifPermissionLauncher =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { _ ->
            startMonitorService()
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        // Real Android screen-capture exclusion for this app's window
        window.setFlags(
            WindowManager.LayoutParams.FLAG_SECURE,
            WindowManager.LayoutParams.FLAG_SECURE
        )

        setContentView(R.layout.activity_main)

        statusValue = findViewById(R.id.tv_overall_status)
        serviceStateValue = findViewById(R.id.tv_service_state)
        detailsValue = findViewById(R.id.tv_details)
        btnSecure = findViewById(R.id.btn_secure)

        btnSecure.setOnClickListener {
            if (ShieldMonitorService.isRunning) {
                stopMonitorService()
            } else {
                ensureNotificationAndStart()
            }
        }

        renderCurrentPosture()
    }

    override fun onStart() {
        super.onStart()
        val filter = IntentFilter(ShieldMonitorService.ACTION_POSTURE_UPDATE)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            registerReceiver(postureReceiver, filter, RECEIVER_NOT_EXPORTED)
        } else {
            @Suppress("DEPRECATION")
            registerReceiver(postureReceiver, filter)
        }
        renderCurrentPosture()
    }

    override fun onStop() {
        unregisterReceiver(postureReceiver)
        super.onStop()
    }

    private fun ensureNotificationAndStart() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS)
            != PackageManager.PERMISSION_GRANTED
        ) {
            notifPermissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
            return
        }
        startMonitorService()
    }

    private fun startMonitorService() {
        val intent = Intent(this, ShieldMonitorService::class.java).apply {
            action = ShieldMonitorService.ACTION_START
        }
        ContextCompat.startForegroundService(this, intent)
        renderCurrentPosture()
    }

    private fun stopMonitorService() {
        val intent = Intent(this, ShieldMonitorService::class.java).apply {
            action = ShieldMonitorService.ACTION_STOP
        }
        startService(intent)
        renderCurrentPosture()
    }

    private fun renderCurrentPosture() {
        val posture = DeviceSecurityInspector.inspect(this)
        val running = ShieldMonitorService.isRunning

        statusValue.text = "Device security posture: ${posture.overallStatus}"
        serviceStateValue.text = if (running) {
            "Posture monitor: Active (best-effort; Android may stop it)"
        } else {
            "Posture monitor: Inactive"
        }

        btnSecure.text = if (running) "Stop monitoring" else "Secure"

        detailsValue.text = buildString {
            appendLine("• Screen capture: Protected only inside Akhil Shield (FLAG_SECURE)")
            appendLine("• Screen Lock / PIN: ${if (posture.deviceLockSecure) "Enabled" else "Not configured"}")
            appendLine("• USB Debugging (ADB): ${when (posture.adbEnabled) {
                true -> "Enabled (Review)"
                false -> "Disabled"
                null -> "Unavailable"
            }}")
            appendLine("• VPN Transport: ${if (posture.vpnActive) "Active" else "Not active"}")
            appendLine("• OS Build Tags: ${if (posture.releaseBuild) "Release-key tag present" else "No release-key tag (Review)"}")
            appendLine()
            appendLine("Scope: Checks these posture indicators only; it does not scan for or block malware.")
            appendLine("Monitoring is best-effort and Android system policies may stop the service.")
            append("For Windows, install AkhilShield.Desktop.exe on that laptop.")
        }
    }
}
