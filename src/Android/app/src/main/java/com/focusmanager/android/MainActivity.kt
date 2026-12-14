package com.focusmanager.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.ui.FocusSessionScreen
import com.focusmanager.android.ui.FocusSessionViewModel
import com.focusmanager.android.ui.SessionServiceController
import com.focusmanager.android.ui.sites.SiteRulesScreen
import com.focusmanager.android.ui.sites.SiteRulesViewModel
import com.focusmanager.android.ui.theme.FocusManagerTheme

/** Top-level destinations of the single-activity app. */
private enum class Destination {
    SESSION,
    WEBSITE_RULES,
}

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

    private val siteRulesViewModel: SiteRulesViewModel by viewModels {
        SiteRulesViewModel.Factory((application as FocusManagerApplication).siteRuleRepository)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            FocusManagerTheme {
                var destination by rememberSaveable { mutableStateOf(Destination.SESSION) }
                when (destination) {
                    Destination.SESSION -> {
                        val state by viewModel.uiState.collectAsStateWithLifecycle()
                        FocusSessionScreen(
                            state = state,
                            onToggleSession = viewModel::onSessionToggled,
                            onOpenWebsiteRules = { destination = Destination.WEBSITE_RULES },
                        )
                    }
                    Destination.WEBSITE_RULES -> {
                        val sitesState by siteRulesViewModel.uiState.collectAsStateWithLifecycle()
                        SiteRulesScreen(
                            state = sitesState,
                            onAddPattern = siteRulesViewModel::addPattern,
                            onRemovePattern = siteRulesViewModel::removePattern,
                            onModeSelected = siteRulesViewModel::setMode,
                            onInputChanged = siteRulesViewModel::clearFeedback,
                            onBack = {
                                siteRulesViewModel.clearFeedback()
                                destination = Destination.SESSION
                            },
                        )
                    }
                }
            }
        }
    }
}
