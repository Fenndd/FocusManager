package com.focusmanager.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.runtime.getValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.ui.FocusSessionScreen
import com.focusmanager.android.ui.FocusSessionViewModel
import com.focusmanager.android.ui.SessionServiceController
import com.focusmanager.android.ui.theme.FocusManagerTheme

class MainActivity : ComponentActivity() {

    private val viewModel: FocusSessionViewModel by viewModels {
        val app = application as FocusManagerApplication
        FocusSessionViewModel.Factory(
            repository = app.sessionStateRepository,
            serviceController = SessionServiceController { running ->
                if (running) {
                    FocusSessionService.start(applicationContext)
                } else {
                    FocusSessionService.stop(applicationContext)
                }
            },
        )
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            FocusManagerTheme {
                val state by viewModel.uiState.collectAsStateWithLifecycle()
                FocusSessionScreen(
                    state = state,
                    onToggleSession = viewModel::onSessionToggled,
                )
            }
        }
    }
}
