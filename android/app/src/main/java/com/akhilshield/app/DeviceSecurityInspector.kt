package com.akhilshield.app

import android.app.KeyguardManager
import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.os.Build
import android.provider.Settings

data class AndroidSecurityPosture(
    val overallStatus: String,
    val deviceLockSecure: Boolean,
    val adbEnabled: Boolean?,
    val vpnActive: Boolean,
    val releaseBuild: Boolean,
    val checkedAtMillis: Long
)

object DeviceSecurityInspector {

    fun inspect(context: Context): AndroidSecurityPosture {
        val keyguard = context.getSystemService(Context.KEYGUARD_SERVICE) as? KeyguardManager
        val lockSecure = keyguard?.isDeviceSecure == true

        val adbEnabled = try {
            Settings.Global.getInt(context.contentResolver, Settings.Global.ADB_ENABLED, 0) == 1
        } catch (_: SecurityException) {
            null
        }

        val vpnActive = isVpnActive(context)
        val releaseBuild = Build.TAGS?.contains("release-keys") == true &&
            Build.TAGS?.contains("test-keys") != true

        val overall = when {
            !lockSecure || !releaseBuild || adbEnabled == true -> "Review recommended"
            adbEnabled == null -> "Some checks unavailable"
            else -> "No flagged baseline issues"
        }

        return AndroidSecurityPosture(
            overallStatus = overall,
            deviceLockSecure = lockSecure,
            adbEnabled = adbEnabled,
            vpnActive = vpnActive,
            releaseBuild = releaseBuild,
            checkedAtMillis = System.currentTimeMillis()
        )
    }

    private fun isVpnActive(context: Context): Boolean {
        val cm = context.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager
            ?: return false
        val active = cm.activeNetwork ?: return false
        val caps = cm.getNetworkCapabilities(active) ?: return false
        return caps.hasTransport(NetworkCapabilities.TRANSPORT_VPN)
    }
}
