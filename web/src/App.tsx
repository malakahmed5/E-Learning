import { lazy, Suspense, type ReactNode } from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router-dom";
import { AuthProvider, useAuth } from "./auth/AuthContext";
import { LoadingScreen } from "./components/ui";
import { I18nProvider } from "./i18n";
import { AcceptInvitePage } from "./pages/AcceptInvitePage";
import { ForgotPasswordPage } from "./pages/ForgotPasswordPage";
import { ActivatePage } from "./pages/ActivatePage";
import { ChangePasswordPage } from "./pages/ChangePasswordPage";
import { ChooseTeacherPage } from "./pages/ChooseTeacherPage";
import { HomePage } from "./pages/HomePage";
import { LoginPage } from "./pages/LoginPage";
import { TwoFactorPage } from "./pages/TwoFactorPage";
import { DashboardPage } from "./pages/admin/DashboardPage";
import { TeachersPage } from "./pages/admin/TeachersPage";
import { CodesPage } from "./pages/admin/CodesPage";
import { TermsPage } from "./pages/admin/TermsPage";
import { AiPlansPage } from "./pages/admin/AiPlansPage";
import { OwnerTeacherPage } from "./pages/admin/OwnerTeacherPage";
import { FinancePage } from "./pages/admin/FinancePage";
import { MessagePlansPage } from "./pages/admin/MessagePlansPage";
import { WhatsAppPage } from "./pages/teacher/WhatsAppPage";
import { AiPage } from "./pages/teacher/AiPage";
import { ActivityLogPage } from "./pages/teacher/ActivityLogPage";
import { BoardPage } from "./pages/teacher/BoardPage";
import { CardsPage } from "./pages/teacher/CardsPage";
import { JoinRequestsPage } from "./pages/teacher/JoinRequestsPage";
import { MyPage } from "./pages/teacher/MyPage";
import { SetupPage } from "./pages/teacher/SetupPage";
import { TeacherCodesPage } from "./pages/teacher/TeacherCodesPage";
import { TeacherPublicPage } from "./pages/TeacherPublicPage";
import { DomainStart } from "./pages/DomainStart";
import { AssistantsPage } from "./pages/teacher/AssistantsPage";
import { CentersPage } from "./pages/teacher/CentersPage";
import { GroupsPage } from "./pages/teacher/GroupsPage";
import { StudentsPage } from "./pages/teacher/StudentsPage";
import { SupportPage } from "./pages/SupportPage";
import type { Role } from "./api/types";

// The question bank carries the equation libraries (KaTeX, MathLive), so it is loaded only when opened:
// students and the other pages do not download them.
const QuestionBankPage = lazy(() => import("./pages/teacher/QuestionBankPage").then((module) => ({ default: module.QuestionBankPage })));
const HomeworkPage = lazy(() => import("./pages/teacher/HomeworkPage").then((module) => ({ default: module.HomeworkPage })));
const HomeworkSubmissionsPage = lazy(() => import("./pages/teacher/HomeworkSubmissionsPage").then((module) => ({ default: module.HomeworkSubmissionsPage })));
const ExamsPage = lazy(() => import("./pages/teacher/ExamsPage").then((module) => ({ default: module.ExamsPage })));
const ExamResultsPage = lazy(() => import("./pages/teacher/ExamResultsPage").then((module) => ({ default: module.ExamResultsPage })));
const TakeExamPage = lazy(() => import("./pages/student/TakeExamPage").then((module) => ({ default: module.TakeExamPage })));
const LeaderboardPage = lazy(() => import("./pages/LeaderboardPage").then((module) => ({ default: module.LeaderboardPage })));
const AnalyticsPage = lazy(() => import("./pages/teacher/AnalyticsPage").then((module) => ({ default: module.AnalyticsPage })));
const ChatPage = lazy(() => import("./pages/ChatPage").then((module) => ({ default: module.ChatPage })));
const SolveHomeworkPage = lazy(() => import("./pages/student/SolveHomeworkPage").then((module) => ({ default: module.SolveHomeworkPage })));

export function App() {
  return (
    <I18nProvider>
      <AuthProvider>
        <BrowserRouter>
          <AppRoutes />
        </BrowserRouter>
      </AuthProvider>
    </I18nProvider>
  );
}

function AppRoutes() {
  const { isRestoring } = useAuth();

  // Wait until we know whether the user is still logged in, so we do not flash the login page.
  if (isRestoring) {
    return <LoadingScreen />;
  }

  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/two-factor" element={<TwoFactorPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/accept-invite" element={<AcceptInvitePage />} />
      <Route path="/activate" element={<ActivatePage />} />

      <Route path="/change-password" element={<RequireLogin allowPasswordChange><ChangePasswordPage /></RequireLogin>} />
      <Route path="/choose-teacher" element={<RequireLogin><ChooseTeacherPage /></RequireLogin>} />
      <Route path="/admin/dashboard" element={<RequireAdmin><DashboardPage /></RequireAdmin>} />
      <Route path="/admin/teachers" element={<RequireAdmin><TeachersPage /></RequireAdmin>} />
      <Route path="/admin/terms" element={<RequireAdmin><TermsPage /></RequireAdmin>} />
      <Route path="/admin/ai" element={<RequireAdmin><AiPlansPage /></RequireAdmin>} />
      <Route path="/admin/teacher/:tenantId" element={<RequireAdmin><OwnerTeacherPage /></RequireAdmin>} />
      <Route path="/admin/finance" element={<RequireAdmin><FinancePage /></RequireAdmin>} />
      <Route path="/admin/whatsapp" element={<RequireAdmin><MessagePlansPage /></RequireAdmin>} />
      <Route path="/admin/support" element={<RequireAdmin><SupportPage asOwner /></RequireAdmin>} />
      <Route path="/support" element={<RequireRole roles={["Teacher", "Assistant", "Student"]}><SupportPage /></RequireRole>} />
      <Route path="/whatsapp" element={<RequireRole roles={["Teacher"]}><WhatsAppPage /></RequireRole>} />
      <Route path="/ai" element={<RequireRole roles={["Teacher", "Assistant"]}><AiPage /></RequireRole>} />
      <Route path="/ai/chat" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><ChatPage /></Suspense></RequireRole>} />
      <Route path="/leaderboard" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><LeaderboardPage /></Suspense></RequireRole>} />
      <Route path="/my/points" element={<RequireRole roles={["Student"]}><Suspense fallback={<LoadingScreen />}><LeaderboardPage /></Suspense></RequireRole>} />
      <Route path="/analytics" element={<RequireRole roles={["Teacher"]}><Suspense fallback={<LoadingScreen />}><AnalyticsPage /></Suspense></RequireRole>} />
      <Route path="/my/chat" element={<RequireRole roles={["Student"]}><Suspense fallback={<LoadingScreen />}><ChatPage /></Suspense></RequireRole>} />
      <Route path="/admin/codes" element={<RequireAdmin><CodesPage /></RequireAdmin>} />

      <Route path="/t/:slug" element={<TeacherPublicPage />} />
      <Route path="/setup" element={<RequireRole roles={["Teacher"]}><SetupPage /></RequireRole>} />
      <Route path="/my-page" element={<RequireRole roles={["Teacher"]}><MyPage /></RequireRole>} />
      <Route path="/cards" element={<RequireRole roles={["Teacher", "Assistant"]}><CardsPage /></RequireRole>} />
      <Route path="/join-requests" element={<RequireRole roles={["Teacher", "Assistant"]}><JoinRequestsPage /></RequireRole>} />
      <Route path="/codes" element={<RequireRole roles={["Teacher", "Assistant"]}><TeacherCodesPage /></RequireRole>} />
      <Route path="/exams" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><ExamsPage /></Suspense></RequireRole>} />
      <Route path="/exams/:examId" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><ExamResultsPage /></Suspense></RequireRole>} />
      <Route path="/my/exams/attempts/:attemptId" element={<RequireRole roles={["Student"]}><Suspense fallback={<LoadingScreen />}><TakeExamPage /></Suspense></RequireRole>} />
      <Route path="/homework" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><HomeworkPage /></Suspense></RequireRole>} />
      <Route path="/homework/targets/:targetId" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><HomeworkSubmissionsPage /></Suspense></RequireRole>} />
      <Route path="/my/homework/:targetId" element={<RequireRole roles={["Student"]}><Suspense fallback={<LoadingScreen />}><SolveHomeworkPage /></Suspense></RequireRole>} />
      <Route path="/question-bank" element={<RequireRole roles={["Teacher", "Assistant"]}><Suspense fallback={<LoadingScreen />}><QuestionBankPage /></Suspense></RequireRole>} />
      <Route path="/board" element={<RequireRole roles={["Teacher", "Assistant"]}><BoardPage /></RequireRole>} />
      <Route path="/students" element={<RequireRole roles={["Teacher", "Assistant"]}><StudentsPage /></RequireRole>} />
      <Route path="/groups" element={<RequireRole roles={["Teacher", "Assistant"]}><GroupsPage /></RequireRole>} />
      <Route path="/centers" element={<RequireRole roles={["Teacher", "Assistant"]}><CentersPage /></RequireRole>} />
      <Route path="/assistants" element={<RequireRole roles={["Teacher"]}><AssistantsPage /></RequireRole>} />
      <Route path="/activity" element={<RequireRole roles={["Teacher"]}><ActivityLogPage /></RequireRole>} />

      <Route path="/" element={<DomainStart><RequireLogin><StartPage /></RequireLogin></DomainStart>} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

// These guards only decide what the browser shows. They are NOT the security:
// the API checks the token and the permissions on every request.

// Someone whose password was chosen by another person is sent to choose their own before anything else.
function RequireLogin({ children, allowPasswordChange = false }: { children: ReactNode; allowPasswordChange?: boolean }) {
  const { session } = useAuth();
  if (!session) {
    return <Navigate to="/login" replace />;
  }
  if (session.account.mustChangePassword && !allowPasswordChange) {
    return <Navigate to="/change-password" replace />;
  }
  return <>{children}</>;
}

function RequireAdmin({ children }: { children: ReactNode }) {
  const { session } = useAuth();
  if (!session) {
    return <Navigate to="/login" replace />;
  }
  if (session.account.mustChangePassword) {
    return <Navigate to="/change-password" replace />;
  }
  if (!session.account.isPlatformAdmin) {
    return <Navigate to="/" replace />;
  }
  return <>{children}</>;
}

// For pages inside a teacher's platform that only some roles may open.
function RequireRole({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { session } = useAuth();
  if (!session) {
    return <Navigate to="/login" replace />;
  }
  if (session.account.mustChangePassword) {
    return <Navigate to="/change-password" replace />;
  }

  const role = session.activeMembership?.role;
  if (!role || !roles.includes(role)) {
    return <Navigate to="/" replace />;
  }
  return <>{children}</>;
}

// Decides where a logged-in user starts.
function StartPage() {
  const { session } = useAuth();
  if (!session) {
    return null;
  }

  // Inside a teacher's platform.
  if (session.activeMembership) {
    return <HomePage />;
  }

  // The platform team works outside any teacher.
  if (session.account.isPlatformAdmin) {
    return <Navigate to="/admin/dashboard" replace />;
  }

  // Several teachers (or none): the user has to choose.
  return <Navigate to="/choose-teacher" replace />;
}
