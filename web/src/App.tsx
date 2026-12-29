import { createBrowserRouter, Navigate, RouterProvider, useRouteError } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AuthProvider } from './auth/AuthProvider'
import { ThemeProvider } from './theme/ThemeProvider'
import { ToastProvider } from './components/ui/Toast'
import { AppShell } from './components/layout/AppShell'
import { PublicLayout, RequireAuth } from './components/layout/PublicLayout'
import { LandingPage } from './pages/LandingPage'
import { LoginPage } from './pages/LoginPage'
import { RegisterPage } from './pages/RegisterPage'
import { ForgotPasswordPage } from './pages/ForgotPasswordPage'
import { ResetPasswordPage } from './pages/ResetPasswordPage'
import { DashboardPage } from './pages/DashboardPage'
import { CasesPage } from './pages/CasesPage'
import { CreateCasePage } from './pages/CreateCasePage'
import { CaseDetailsPage } from './pages/CaseDetailsPage'
import { AssignInvestigatorPage } from './pages/AssignInvestigatorPage'
import { EvidenceListPage } from './pages/EvidenceListPage'
import { EvidenceUploadPage } from './pages/EvidenceUploadPage'
import { EvidenceDetailsPage } from './pages/EvidenceDetailsPage'
import { InvestigationsPage } from './pages/InvestigationsPage'
import { AnalysisRunPage } from './pages/AnalysisRunPage'
import { FindingsPage } from './pages/FindingsPage'
import { ReportsPage } from './pages/ReportsPage'
import { ProcessTreePage } from './pages/ProcessTreePage'
import { CorrelationPage } from './pages/CorrelationPage'
import { TimelinePage } from './pages/TimelinePage'
import { AiInvestigationPage } from './pages/AiInvestigationPage'
import { ActivityPage } from './pages/ActivityPage'
import { NotificationsPage } from './pages/NotificationsPage'
import { SettingsPage } from './pages/SettingsPage'
import { ErrorState } from './components/ui/Feedback'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: (count, error) => {
        const status = (error as { status?: number }).status
        if (status && [400, 401, 403, 404, 409, 422, 429].includes(status)) return false
        return count < 1
      },
      refetchOnWindowFocus: false,
      staleTime: 10_000,
    },
  },
})

function RouteError() {
  const error = useRouteError()
  const message = error instanceof Error ? error.message : 'An unexpected error occurred.'
  return (
    <div className="p-8">
      <ErrorState title="Page error" message={message} />
    </div>
  )
}

const router = createBrowserRouter([
  {
    element: <PublicLayout />,
    errorElement: <RouteError />,
    children: [
      { path: '/', element: <LandingPage /> },
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
      { path: '/forgot-password', element: <ForgotPasswordPage /> },
      { path: '/reset-password', element: <ResetPasswordPage /> },
    ],
  },
  {
    element: (
      <RequireAuth>
        <AppShell />
      </RequireAuth>
    ),
    errorElement: <RouteError />,
    children: [
      { path: '/dashboard', element: <DashboardPage /> },
      { path: '/cases', element: <CasesPage /> },
      { path: '/cases/new', element: <CreateCasePage /> },
      { path: '/cases/:caseId', element: <CaseDetailsPage /> },
      { path: '/cases/:caseId/assign', element: <AssignInvestigatorPage /> },
      { path: '/evidence', element: <EvidenceListPage /> },
      { path: '/evidence/upload', element: <EvidenceUploadPage /> },
      { path: '/evidence/:evidenceId', element: <EvidenceDetailsPage /> },
      { path: '/investigations', element: <InvestigationsPage /> },
      { path: '/analysis-runs/:runId', element: <AnalysisRunPage /> },
      { path: '/findings', element: <FindingsPage /> },
      { path: '/reports', element: <ReportsPage /> },
      { path: '/process-tree', element: <ProcessTreePage /> },
      { path: '/correlation', element: <CorrelationPage /> },
      { path: '/timeline', element: <TimelinePage /> },
      { path: '/ai-investigation', element: <AiInvestigationPage /> },
      { path: '/activity', element: <ActivityPage /> },
      { path: '/notifications', element: <NotificationsPage /> },
      { path: '/settings', element: <SettingsPage /> },
      { path: '/app', element: <Navigate to="/dashboard" replace /> },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
])

export default function App() {
  return (
    <ThemeProvider>
      <QueryClientProvider client={queryClient}>
        <ToastProvider>
          <AuthProvider>
            <RouterProvider router={router} />
          </AuthProvider>
        </ToastProvider>
      </QueryClientProvider>
    </ThemeProvider>
  )
}

