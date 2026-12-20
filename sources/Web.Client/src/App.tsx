import { Navigate, Route, Routes } from 'react-router'
import { RequireAuth } from '@/auth/RequireAuth'
import { AppLayout } from '@/components/layout/AppLayout'
import { ActivatePage } from '@/pages/ActivatePage'
import { AreaPage } from '@/pages/AreaPage'
import { PlayPage } from '@/pages/PlayPage'
import { ForgotPasswordPage } from '@/pages/ForgotPasswordPage'
import { GamePage } from '@/pages/GamePage'
import { StartPage } from '@/pages/StartPage'
import { LoginPage } from '@/pages/LoginPage'
import { PlayerProfilePage } from '@/pages/PlayerProfilePage'
import { ProfilePage } from '@/pages/ProfilePage'
import { RegisterPage } from '@/pages/RegisterPage'
import { ResetPasswordPage } from '@/pages/ResetPasswordPage'
import { StatisticsPage } from '@/pages/StatisticsPage'
import { BotsPage } from '@/pages/BotsPage'
import { SettingsPage } from '@/pages/SettingsPage'
import { BoardResumePage } from '@/pages/board/BoardResumePage'
import { BoardPage } from '@/pages/board/BoardPage'
import { BoardSetupPage } from '@/pages/board/BoardSetupPage'
import { PairPage } from '@/pages/board/PairPage'
import { SensorPage } from '@/pages/board/SensorPage'
import { useDevice } from '@/auth/useDevice'

export function App() {
  const { device } = useDevice()

  // Board-Modus: Das Gerät kennt nur das Board und die Spielansicht.
  if (device) {
    return (
      <Routes>
        <Route path="/board" element={<BoardPage />} />
        <Route element={<RequireAuth allowDevice />}>
          <Route path="/game/:gameId" element={<GamePage />} />
        </Route>
        <Route path="*" element={<Navigate to="/board" replace />} />
      </Routes>
    )
  }

  return (
    <Routes>
      {/* Ohne App-Bar: Anmeldung & Co. sowie die Spielansicht (volle Höhe für die Eingabe) */}
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/activate" element={<ActivatePage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route path="/sensor" element={<SensorPage />} />
      <Route path="/board" element={<BoardResumePage />} />
      <Route element={<RequireAuth />}>
        <Route path="/game/:gameId" element={<GamePage />} />
        <Route path="/board/setup" element={<BoardSetupPage />} />
      </Route>

      <Route element={<AppLayout />}>
        <Route path="/" element={<StartPage />} />
        <Route path="/players/:userId" element={<PlayerProfilePage />} />
        <Route element={<RequireAuth />}>
          <Route path="/play" element={<PlayPage />} />
          <Route path="/training" element={<AreaPage area="Training" />} />
          {/* frühere Bereiche */}
          <Route path="/local" element={<Navigate to="/play" replace />} />
          <Route path="/online" element={<Navigate to="/play" replace />} />
          <Route path="/profile" element={<ProfilePage />} />
          <Route path="/settings" element={<SettingsPage />} />
          <Route path="/pair" element={<PairPage />} />
          <Route path="/statistics" element={<StatisticsPage />} />
          <Route path="/bots" element={<BotsPage />} />
        </Route>
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
