package com.focusmanager.android.ui.blocking

import android.content.Intent
import android.os.Bundle
import android.view.ViewTreeObserver
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
import com.focusmanager.android.enforcement.DenialReason
import com.focusmanager.android.notifications.DenialDisplayVisibility
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.ui.theme.FocusManagerTheme

/** An ordinary non-exported screen in its own task, not a window over another application. */
class BlockingActivity : ComponentActivity() {
    private var token by mutableStateOf<String?>(null)
    private var drawnToken: String? = null
    private val noticeVisibility = DenialDisplayVisibility()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        token = intent.getStringExtra(FocusSessionService.EXTRA_DENIAL_TOKEN)
        if (token == null || FocusSessionService.denial.value?.token != token) {
            finish()
            return
        }
        setContent {
            val current by FocusSessionService.denial.collectAsStateWithLifecycle()
            val block = current?.takeIf { it.token == token }
            if (block == null) {
                LaunchedEffect(Unit) { finish() }
                return@setContent
            }
            DisposableEffect(block.token) {
                val decor = window.decorView
                val observer = decor.viewTreeObserver
                var posted = false
                val listener = ViewTreeObserver.OnDrawListener {
                    if (!posted) {
                        posted = true
                        // Register before the frame, confirm after the draw pass has completed.
                        decor.post {
                            if (token == block.token) {
                                drawnToken = block.token
                                acknowledgeIfVisible()
                            }
                        }
                    }
                }
                observer.addOnDrawListener(listener)
                onDispose {
                    if (observer.isAlive) observer.removeOnDrawListener(listener)
                }
            }
            val label by produceState<String?>(null, block.packageName) {
                val app = application as FocusManagerApplication
                value = try {
                    app.appRuleRepository.labelFor(block.packageName)
                } catch (_: SecurityException) {
                    null
                }
            }
            BackHandler { home() }
            FocusManagerTheme {
                Surface(Modifier.fillMaxSize()) {
                    Column(
                        Modifier.verticalScroll(rememberScrollState()).padding(28.dp),
                        verticalArrangement = Arrangement.spacedBy(20.dp, alignment = Alignment.CenterVertically),
                    ) {
                        Text(stringResource(R.string.app_blocked), style = MaterialTheme.typography.headlineMedium)
                        label?.takeIf { it.isNotBlank() && it != block.packageName }?.let {
                            Text(it, style = MaterialTheme.typography.titleLarge)
                        }
                        Text(block.packageName, style = MaterialTheme.typography.bodyLarge)
                        Text(
                            stringResource(
                                when (block.reason) {
                                    DenialReason.BLOCKLIST -> R.string.in_blocklist
                                    DenialReason.OUTSIDE_ALLOWLIST -> R.string.outside_allowlist
                                },
                            ),
                        )
                        Button(onClick = ::home) { Text(stringResource(R.string.return_home)) }
                    }
                }
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        val next = intent.getStringExtra(FocusSessionService.EXTRA_DENIAL_TOKEN) ?: return
        if (FocusSessionService.denial.value?.token != next || token == next) return
        noticeVisibility.invalidate()
        setIntent(intent)
        token = next
        drawnToken = null
    }

    override fun onResume() {
        super.onResume()
        window.decorView.post { acknowledgeIfVisible() }
    }

    override fun onPause() {
        noticeVisibility.invalidate()
        super.onPause()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        if (!hasFocus) noticeVisibility.invalidate()
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) acknowledgeIfVisible()
    }

    override fun onStop() {
        super.onStop()
        if (!isChangingConfigurations) token?.let { FocusSessionService.dismissDisplay?.invoke(it) }
    }

    private fun acknowledgeIfVisible() {
        val current = token ?: return
        val stillVisible = noticeVisibility.capture {
            !isFinishing && !isDestroyed && token == current && drawnToken == current &&
                hasWindowFocus() && lifecycle.currentState.isAtLeast(Lifecycle.State.RESUMED)
        }
        if (stillVisible()) FocusSessionService.acknowledgeDisplay?.invoke(current, stillVisible)
    }

    private fun home() {
        startActivity(Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        finish()
    }
}
