// Every API endpoint the website uses, as one small function each.
// Pages call these functions and never build URLs themselves.

import { apiBlobUrl, apiRequest, apiUpload } from "./client";
import type {
  AiPlan,
  AiPlanInput,
  AiStatus,
  AiTeacher,
  ChapterMaterial,
  ChatHome,
  ChatThread,
  Analytics,
  Leaderboard,
  PointsSettings,
  Expense,
  OwnerGrowth,
  SupportThread,
  SupportTicket,
  OwnerTeacher,
  Finance,
  MessagePlan,
  MessageTeacher,
  ParentMessage,
  WhatsAppSettings,
  WhatsAppStatus,
  StartChatInput,
  AttemptReview,
  Exam,
  ExamInput,
  ExamResults,
  ExamSession,
  HonourEntry,
  MyExamItem,
  Quiz,
  QuizResult,
  AnswerInput,
  Homework,
  HomeworkInput,
  MyHomework,
  MyHomeworkItem,
  SubmissionReview,
  TargetSubmissions,
  Chapter,
  Difficulty,
  ImportPreview,
  Question,
  QuestionInput,
  QuestionKind,
  AcademicTerm,
  AttendanceStatus,
  JoinForm,
  JoinRequest,
  MakeUpCandidate,
  PaymentMode,
  PublicGroup,
  ScanResult,
  StudentCard,
  TeacherCodeStats,
  TeacherProfile,
  TeacherSettings,
  TenantBranding,
  DashboardOverview,
  DashboardSecurity,
  DashboardTeacher,
  Board,
  BoardFilter,
  TrackingColumn,
  Assistant,
  AuditLogEntry,
  CodeItem,
  CodeKind,
  CodeState,
  CodeStats,
  GeneratedBatch,
  RedeemResult,
  SubscriptionStatus,
  Center,
  CreateAssistantResponse,
  DeviceReset,
  Group,
  GroupInput,
  Paginated,
  Student,
  StudentInput,
  CreateTenantResponse,
  NewStaffInput,
  Permission,
  StaffAlert,
  LoginResponse,
  Session,
  Tenant,
  TenantProfile,
} from "./types";

// ---------- Login ----------

// "login" is a mobile number, an email or a username.
export function login(login: string, password: string, deviceId: string) {
  return apiRequest<LoginResponse>("/api/auth/login", {
    method: "POST",
    anonymous: true,
    body: { login, password, deviceId },
  });
}

// Staff: email a new login code (the server allows one per minute).
export function resendLoginCode(challengeToken: string) {
  return apiRequest<LoginResponse>("/api/auth/two-factor/resend", {
    method: "POST",
    anonymous: true,
    body: { challengeToken },
  });
}

// Emails a password reset code. The answer is the same whether or not the number is registered.
export function forgotPassword(phoneNumber: string) {
  return apiRequest<void>("/api/auth/forgot-password", { method: "POST", anonymous: true, body: { phoneNumber } });
}

// Students send the same device id as in the login step.
export function verifyTwoFactor(challengeToken: string, code: string, deviceId: string) {
  return apiRequest<Session>("/api/auth/two-factor/verify", {
    method: "POST",
    anonymous: true,
    body: { challengeToken, code, deviceId },
  });
}

// The logged-in person chooses a new password (required when someone else chose the first one).
export function changePassword(currentPassword: string, newPassword: string) {
  return apiRequest<void>("/api/account/password", { method: "PUT", body: { currentPassword, newPassword } });
}

// Also used to choose or switch teacher: pass the teacher's id.
export function refreshSession(refreshToken: string, deviceId: string | null, tenantId: number | null) {
  return apiRequest<Session>("/api/auth/refresh", {
    method: "POST",
    anonymous: true,
    body: { refreshToken, deviceId, tenantId },
  });
}

export function logout(refreshToken: string) {
  return apiRequest<void>("/api/auth/logout", {
    method: "POST",
    anonymous: true,
    body: { refreshToken },
  });
}

export function acceptInvite(phoneNumber: string, inviteCode: string, password: string) {
  return apiRequest<void>("/api/auth/accept-invite", {
    method: "POST",
    anonymous: true,
    body: { phoneNumber, inviteCode, password },
  });
}

// ---------- Inside a teacher's platform ----------

export function getMyProfile() {
  return apiRequest<TenantProfile>("/api/profile");
}

// ---------- Platform admin ----------

export function listTenants() {
  return apiRequest<Tenant[]>("/api/admin/tenants");
}

export function createTenant(input: {
  slug: string;
  displayName: string;
  teacherFullName: string;
  teacherPhoneNumber: string;
  teacherEmail: string;
  teacherUsername: string;
  teacherPassword: string;
}) {
  return apiRequest<CreateTenantResponse>("/api/admin/tenants", { method: "POST", body: input });
}

export function setTenantStatus(tenantId: number, isActive: boolean) {
  return apiRequest<void>(`/api/admin/tenants/${tenantId}/status`, { method: "PUT", body: { isActive } });
}

export function resetTeacherPassword(tenantId: number, newPassword: string) {
  return apiRequest<void>(`/api/admin/tenants/${tenantId}/teacher-password`, { method: "PUT", body: { newPassword } });
}

// The owner manages a teacher's assistants.
export function listTenantAssistants(tenantId: number) {
  return apiRequest<Assistant[]>(`/api/admin/tenants/${tenantId}/assistants`);
}

export function createTenantAssistant(tenantId: number, input: NewStaffInput) {
  return apiRequest<CreateAssistantResponse>(`/api/admin/tenants/${tenantId}/assistants`, { method: "POST", body: input });
}

export function resetTenantAssistantPassword(tenantId: number, assistantId: number, newPassword: string) {
  return apiRequest<void>(`/api/admin/tenants/${tenantId}/assistants/${assistantId}/password`, { method: "PUT", body: { newPassword } });
}

export function listAcademicTerms() {
  return apiRequest<AcademicTerm[]>("/api/admin/academic-terms");
}

export function createAcademicTerm(input: { name: string; startDate: string; endDate: string }) {
  return apiRequest<AcademicTerm>("/api/admin/academic-terms", { method: "POST", body: input });
}

// ---------- Teacher management (inside a teacher's platform) ----------

// Builds "?a=1&b=2" from an object, skipping empty values.
function toQuery(values: Record<string, string | number | boolean | null | undefined>): string {
  const params = new URLSearchParams();
  for (const key of Object.keys(values)) {
    const value = values[key];
    if (value !== null && value !== undefined && value !== "") {
      params.set(key, String(value));
    }
  }
  const text = params.toString();
  return text ? `?${text}` : "";
}

export function listCenters() {
  return apiRequest<Center[]>("/api/centers");
}

export function saveCenter(centerId: number | null, input: { name: string; address: string | null }) {
  return centerId === null
    ? apiRequest<Center>("/api/centers", { method: "POST", body: input })
    : apiRequest<Center>(`/api/centers/${centerId}`, { method: "PUT", body: input });
}

export function deleteCenter(centerId: number) {
  return apiRequest<void>(`/api/centers/${centerId}`, { method: "DELETE" });
}

export function listGroups(includeInactive: boolean) {
  return apiRequest<Group[]>(`/api/groups${toQuery({ includeInactive })}`);
}

export function saveGroup(groupId: number | null, input: GroupInput) {
  return groupId === null
    ? apiRequest<Group>("/api/groups", { method: "POST", body: input })
    : apiRequest<Group>(`/api/groups/${groupId}`, { method: "PUT", body: input });
}

export function setGroupActive(groupId: number, isActive: boolean) {
  return apiRequest<void>(`/api/groups/${groupId}/status`, { method: "PUT", body: { isActive } });
}

export function deleteGroup(groupId: number) {
  return apiRequest<void>(`/api/groups/${groupId}`, { method: "DELETE" });
}

export function listStudents(query: {
  search: string;
  groupId: number | null;
  gradeLevel: number | null;
  subscription: "Expired" | "ExpiringSoon" | null;
  pageIndex: number;
  pageSize: number;
}) {
  return apiRequest<Paginated<Student>>(`/api/students${toQuery(query)}`);
}

export function createStudent(input: StudentInput) {
  return apiRequest<Student>("/api/students", { method: "POST", body: input });
}

export function updateStudent(studentId: number, input: StudentInput) {
  // An empty parent number tells the API to keep the saved one.
  const body = {
    ...input,
    parentWhatsApp: input.parentWhatsApp === "" ? null : input.parentWhatsApp,
    email: input.email === "" ? null : input.email,
  };
  return apiRequest<Student>(`/api/students/${studentId}`, { method: "PUT", body });
}

export function setStudentActive(studentId: number, isActive: boolean) {
  return apiRequest<void>(`/api/students/${studentId}/status`, { method: "PUT", body: { isActive } });
}

export function resetStudentDevice(studentId: number) {
  return apiRequest<DeviceReset>(`/api/students/${studentId}/device-reset`, { method: "POST" });
}

export function listAssistants() {
  return apiRequest<Assistant[]>("/api/assistants");
}

export function createAssistant(input: NewStaffInput) {
  return apiRequest<CreateAssistantResponse>("/api/assistants", { method: "POST", body: input });
}

export function setAssistantActive(assistantId: number, isActive: boolean) {
  return apiRequest<void>(`/api/assistants/${assistantId}/status`, { method: "PUT", body: { isActive } });
}

export function listAuditLogs(query: { userId: number | null; pageIndex: number; pageSize: number }) {
  return apiRequest<Paginated<AuditLogEntry>>(`/api/audit-logs${toQuery(query)}`);
}

// ---------- Subscription codes ----------

// Platform owner.
export function generateCodes(input: { type: CodeKind; count: number; redeemBefore: string | null; note: string | null; assignedTenantId?: number | null }) {
  return apiRequest<GeneratedBatch>("/api/admin/codes/batches", { method: "POST", body: input });
}

export function listCodes(query: {
  type: CodeKind | null;
  status: CodeState | null;
  search: string;
  pageIndex: number;
  pageSize: number;
}) {
  return apiRequest<Paginated<CodeItem>>(`/api/admin/codes${toQuery(query)}`);
}

export function getCodeStats() {
  return apiRequest<CodeStats[]>("/api/admin/codes/stats");
}

export function revokeCode(codeId: number) {
  return apiRequest<void>(`/api/admin/codes/${codeId}/revoke`, { method: "POST" });
}

// Student.
export function getMySubscription() {
  return apiRequest<SubscriptionStatus>("/api/subscription");
}

export function redeemCode(code: string) {
  return apiRequest<RedeemResult>("/api/subscription/redeem", { method: "POST", body: { code } });
}

// A new student opens the account with a code and chooses a password.
export function activateAccount(input: { phoneNumber: string; code: string; password: string; tenantSlug: string | null }) {
  return apiRequest<RedeemResult>("/api/auth/activate", { method: "POST", anonymous: true, body: input });
}
// ---------- Monthly tracking board (Module 4) ----------

export function getBoard(query: {
  groupId: number;
  year: number;
  month: number;
  filter: BoardFilter | null;
  columnId: number | null;
  search: string;
}) {
  return apiRequest<Board>(`/api/board${toQuery(query)}`);
}

// status null clears the cell.
export function setAttendance(studentId: number, date: string, status: AttendanceStatus | null) {
  return apiRequest<void>("/api/board/attendance", { method: "PUT", body: { studentId, date, status } });
}

export function closeLesson(groupId: number, date: string) {
  return apiRequest<{ markedAbsent: number }>("/api/board/attendance/close-lesson", { method: "POST", body: { groupId, date } });
}

export function setPayment(studentId: number, year: number, month: number, isPaid: boolean) {
  return apiRequest<void>("/api/board/payments", { method: "PUT", body: { studentId, year, month, isPaid } });
}

export function setColumnDone(studentId: number, columnId: number, isDone: boolean) {
  return apiRequest<void>("/api/board/marks", { method: "PUT", body: { studentId, columnId, isDone } });
}

export function listTrackingColumns(includeArchived: boolean) {
  return apiRequest<TrackingColumn[]>(`/api/tracking-columns${toQuery({ includeArchived })}`);
}

export function createTrackingColumn(input: { name: string; gradeLevel: number | null }) {
  return apiRequest<TrackingColumn>("/api/tracking-columns", { method: "POST", body: input });
}

export function setTrackingColumnArchived(columnId: number, isArchived: boolean) {
  return apiRequest<void>(`/api/tracking-columns/${columnId}/archive`, { method: "PUT", body: { isArchived } });
}

export function setAssistantPermissions(assistantId: number, permissions: Permission[]) {
  return apiRequest<void>(`/api/assistants/${assistantId}/permissions`, { method: "PUT", body: { permissions } });
}

export function resetAssistantPassword(assistantId: number, newPassword: string) {
  return apiRequest<void>(`/api/assistants/${assistantId}/password`, { method: "PUT", body: { newPassword } });
}

// The staff alerts bell.
export function listAlerts() {
  return apiRequest<StaffAlert[]>("/api/alerts");
}

export function resolveAlert(alertId: number) {
  return apiRequest<void>(`/api/alerts/${alertId}/resolve`, { method: "POST" });
}

// Platform owner: email one unused code to a student or a parent.
export function sendCodeByEmail(codeId: number, email: string) {
  return apiRequest<void>(`/api/admin/codes/${codeId}/send-email`, { method: "POST", body: { email } });
}

// ---------- Owner's dashboard ----------

export function getDashboardOverview() {
  return apiRequest<DashboardOverview>("/api/admin/dashboard");
}

export function getDashboardTeachers() {
  return apiRequest<DashboardTeacher[]>("/api/admin/dashboard/teachers");
}

export function getDashboardSecurity() {
  return apiRequest<DashboardSecurity>("/api/admin/dashboard/security");
}

export function unlockAccount(accountId: number) {
  return apiRequest<void>(`/api/admin/dashboard/accounts/${accountId}/unlock`, { method: "POST" });
}

export function clearAccountDevice(accountId: number) {
  return apiRequest<void>(`/api/admin/dashboard/accounts/${accountId}/clear-device`, { method: "POST" });
}

// ---------- Teacher settings ----------

export function getTeacherSettings() {
  return apiRequest<TeacherSettings>("/api/settings");
}

export function setPaymentMode(paymentMode: PaymentMode) {
  return apiRequest<void>("/api/settings/payment-mode", { method: "PUT", body: { paymentMode } });
}

// ---------- Board extras ----------

export function setLessonPayment(studentId: number, date: string, isPaid: boolean) {
  return apiRequest<void>("/api/board/lesson-payments", { method: "PUT", body: { studentId, date, isPaid } });
}

export function listMakeUpCandidates(groupId: number, search: string) {
  return apiRequest<MakeUpCandidate[]>(`/api/board/make-up-candidates${toQuery({ groupId, search })}`);
}

export function addMakeUp(input: { studentId: number; hostGroupId: number; date: string; forDate: string }) {
  return apiRequest<void>("/api/board/make-ups", { method: "POST", body: input });
}

export function removeMakeUp(studentId: number, date: string) {
  return apiRequest<void>(`/api/board/make-ups${toQuery({ studentId, date })}`, { method: "DELETE" });
}

export function scanCard(groupId: number, cardCode: string) {
  return apiRequest<ScanResult>("/api/board/scan", { method: "POST", body: { groupId, cardCode } });
}

export function listStudentCards(groupId: number) {
  return apiRequest<StudentCard[]>(`/api/board/cards${toQuery({ groupId })}`);
}

// ---------- Sign-up on the teacher's link ----------

export function getTenantBranding(slug: string) {
  return apiRequest<TenantBranding>(`/api/auth/tenants/${encodeURIComponent(slug)}`, { anonymous: true });
}

export function findTenantByDomain(host: string) {
  return apiRequest<TenantBranding>(`/api/auth/tenants/by-domain${toQuery({ host })}`, { anonymous: true });
}

export function listPublicGroups(slug: string) {
  return apiRequest<PublicGroup[]>(`/api/public/teachers/${encodeURIComponent(slug)}/groups`, { anonymous: true });
}

export function submitJoinRequest(slug: string, form: JoinForm) {
  return apiRequest<void>(`/api/public/teachers/${encodeURIComponent(slug)}/join`, { method: "POST", anonymous: true, body: form });
}

export function listJoinRequests() {
  return apiRequest<JoinRequest[]>("/api/join-requests");
}

export function approveJoinRequest(requestId: number, groupId: number) {
  return apiRequest<Student>(`/api/join-requests/${requestId}/approve`, { method: "POST", body: { groupId } });
}

export function rejectJoinRequest(requestId: number) {
  return apiRequest<void>(`/api/join-requests/${requestId}/reject`, { method: "POST" });
}

// ---------- Teacher profile ----------

export function getMyBranding() {
  return apiRequest<TeacherProfile>("/api/branding");
}

export function saveMyBranding(input: { subject: string | null; bio: string | null }) {
  return apiRequest<TeacherProfile>("/api/branding", { method: "PUT", body: input });
}

// Pictures are sent as form data, so this one does not use the JSON helper.
export async function uploadBrandingImage(kind: "logo" | "photo", file: File): Promise<TeacherProfile> {
  const form = new FormData();
  form.append("file", file);
  return apiUpload<TeacherProfile>(`/api/branding/images/${kind}`, form);
}

export function removeBrandingImage(kind: "logo" | "photo") {
  return apiRequest<TeacherProfile>(`/api/branding/images/${kind}`, { method: "DELETE" });
}

export function setTeacherDomain(tenantId: number, customDomain: string | null) {
  return apiRequest<void>(`/api/admin/tenants/${tenantId}/domain`, { method: "PUT", body: { customDomain } });
}

// ---------- The teacher's codes to sell ----------

export function listTeacherCodes(query: { status: CodeState | null; search: string; pageIndex: number; pageSize: number }) {
  return apiRequest<Paginated<CodeItem>>(`/api/codes${toQuery(query)}`);
}

export function getTeacherCodeStats() {
  return apiRequest<TeacherCodeStats>("/api/codes/stats");
}

export function handOutCode(codeId: number, note: string) {
  return apiRequest<void>(`/api/codes/${codeId}/hand-out`, { method: "POST", body: { note } });
}

export function sendTeacherCodeByEmail(codeId: number, email: string) {
  return apiRequest<void>(`/api/codes/${codeId}/send-email`, { method: "POST", body: { email } });
}

// ---------- Module 5: chapters, topics and the question bank ----------

export function listChapters(gradeLevel: number, includeArchived = false) {
  return apiRequest<Chapter[]>(`/api/chapters${toQuery({ gradeLevel, includeArchived })}`);
}

export function createChapter(name: string, gradeLevel: number) {
  return apiRequest<Chapter>("/api/chapters", { method: "POST", body: { name, gradeLevel } });
}

export function renameChapter(chapterId: number, name: string) {
  return apiRequest<Chapter>(`/api/chapters/${chapterId}`, { method: "PUT", body: { name } });
}

export function moveChapter(chapterId: number, direction: -1 | 1) {
  return apiRequest<void>(`/api/chapters/${chapterId}/move`, { method: "PUT", body: { direction } });
}

export function setChapterArchived(chapterId: number, isArchived: boolean) {
  return apiRequest<void>(`/api/chapters/${chapterId}/archive`, { method: "PUT", body: { isArchived } });
}

export function addTopic(chapterId: number, name: string) {
  return apiRequest<Chapter>(`/api/chapters/${chapterId}/topics`, { method: "POST", body: { name } });
}

export function renameTopic(topicId: number, name: string) {
  return apiRequest<Chapter>(`/api/topics/${topicId}`, { method: "PUT", body: { name } });
}

export function moveTopic(topicId: number, direction: -1 | 1) {
  return apiRequest<void>(`/api/topics/${topicId}/move`, { method: "PUT", body: { direction } });
}

export function setTopicArchived(topicId: number, isArchived: boolean) {
  return apiRequest<void>(`/api/topics/${topicId}/archive`, { method: "PUT", body: { isArchived } });
}

export function listQuestions(query: {
  gradeLevel: number | null;
  chapterId: number | null;
  topicId: number | null;
  type: QuestionKind | null;
  difficulty: Difficulty | null;
  search: string;
  includeArchived: boolean;
  pageIndex: number;
  pageSize: number;
}) {
  return apiRequest<Paginated<Question>>(`/api/questions${toQuery(query)}`);
}

export function saveQuestion(questionId: number | null, input: QuestionInput) {
  return questionId === null
    ? apiRequest<Question>("/api/questions", { method: "POST", body: input })
    : apiRequest<Question>(`/api/questions/${questionId}`, { method: "PUT", body: input });
}

export function setQuestionArchived(questionId: number, isArchived: boolean) {
  return apiRequest<void>(`/api/questions/${questionId}/archive`, { method: "PUT", body: { isArchived } });
}

export function uploadQuestionImage(file: File) {
  const form = new FormData();
  form.append("file", file);
  return apiUpload<{ id: number }>("/api/questions/images", form, "POST");
}

export function questionImageUrl(imageId: number) {
  return apiBlobUrl(`/api/questions/images/${imageId}`);
}

// E2: import from Word / Excel.
export function questionImportTemplateUrl(format: "xlsx" | "docx") {
  return apiBlobUrl(`/api/questions/import/template?format=${format}`);
}

export function previewQuestionImport(file: File, chapterId: number, difficulty: Difficulty, points: number) {
  const form = new FormData();
  form.append("file", file);
  form.append("chapterId", String(chapterId));
  form.append("difficulty", difficulty);
  form.append("points", String(points));
  return apiUpload<ImportPreview>("/api/questions/import/preview", form, "POST");
}

export function importQuestions(questions: QuestionInput[]) {
  return apiRequest<{ created: number }>("/api/questions/import", { method: "POST", body: { questions } });
}

// ---------- Module 5, phase 2: homework (staff) ----------

export function listHomework(groupId: number | null) {
  return apiRequest<Homework[]>(`/api/homework${toQuery({ groupId })}`);
}

export function createHomework(input: HomeworkInput) {
  return apiRequest<Homework>("/api/homework", { method: "POST", body: input });
}

export function deleteHomework(homeworkId: number) {
  return apiRequest<void>(`/api/homework/${homeworkId}`, { method: "DELETE" });
}

export function getTargetSubmissions(targetId: number) {
  return apiRequest<TargetSubmissions>(`/api/homework/targets/${targetId}/submissions`);
}

export function getSubmission(submissionId: number) {
  return apiRequest<SubmissionReview>(`/api/homework/submissions/${submissionId}`);
}

export function gradeAnswer(answerId: number, points: number) {
  return apiRequest<SubmissionReview>(`/api/homework/answers/${answerId}/grade`, { method: "PUT", body: { points } });
}

export function approveSubmission(submissionId: number) {
  return apiRequest<SubmissionReview>(`/api/homework/submissions/${submissionId}/approve`, { method: "POST" });
}

// ---------- Module 5, phase 2: homework (student) ----------

export function listMyHomework() {
  return apiRequest<MyHomeworkItem[]>("/api/my/homework");
}

export function getMyHomework(targetId: number) {
  return apiRequest<MyHomework>(`/api/my/homework/${targetId}`);
}

export function saveMyAnswer(targetId: number, questionId: number, answer: AnswerInput) {
  return apiRequest<MyHomework>(`/api/my/homework/${targetId}/answers/${questionId}`, { method: "PUT", body: answer });
}

export function submitMyHomework(targetId: number) {
  return apiRequest<MyHomework>(`/api/my/homework/${targetId}/submit`, { method: "POST" });
}

export function uploadAnswerPhoto(file: File) {
  const form = new FormData();
  form.append("file", file);
  return apiUpload<{ id: number }>("/api/my/homework/photos", form, "POST");
}

// ---------- Module 5, phase 2b: quiz, reopening ----------

export function reopenHomework(targetId: number, studentId: number, hours: number) {
  return apiRequest<TargetSubmissions>(`/api/homework/targets/${targetId}/students/${studentId}/reopen`, { method: "POST", body: { hours } });
}

export function resetQuiz(submissionId: number) {
  return apiRequest<TargetSubmissions>(`/api/homework/submissions/${submissionId}/quiz/reset`, { method: "POST" });
}

export function startQuiz(targetId: number) {
  return apiRequest<Quiz>(`/api/my/homework/${targetId}/quiz`, { method: "POST" });
}

export function finishQuiz(targetId: number, attemptId: number, answers: { questionId: number; choiceNumber: number | null; trueFalse: boolean | null }[]) {
  return apiRequest<QuizResult>(`/api/my/homework/${targetId}/quiz/${attemptId}/finish`, { method: "POST", body: { answers } });
}

// ---------- Module 6: AI packages ----------

export function listAiPlans() {
  return apiRequest<AiPlan[]>("/api/admin/ai/plans");
}

export function createAiPlan(input: AiPlanInput) {
  return apiRequest<AiPlan>("/api/admin/ai/plans", { method: "POST", body: input });
}

export function updateAiPlan(planId: number, input: AiPlanInput) {
  return apiRequest<AiPlan>(`/api/admin/ai/plans/${planId}`, { method: "PUT", body: input });
}

export function listAiTeachers() {
  return apiRequest<AiTeacher[]>("/api/admin/ai/teachers");
}

export function activateAiPlan(tenantId: number, planId: number, note: string | null) {
  return apiRequest<AiTeacher>(`/api/admin/ai/teachers/${tenantId}/activate`, { method: "POST", body: { planId, note } });
}

export function stopAiPlan(tenantId: number) {
  return apiRequest<void>(`/api/admin/ai/teachers/${tenantId}/stop`, { method: "POST" });
}

export function generateQuestions(input: { chapterId: number; topicId: number | null; count: number; type: QuestionKind | null; difficulty: Difficulty; notes: string | null }) {
  return apiRequest<ImportPreview>("/api/ai/questions/generate", { method: "POST", body: input });
}

export function suggestHomeworkGrade(answerId: number) {
  return apiRequest<{ answerId: number; points: number; maxPoints: number; reason: string }>(`/api/ai/suggest/homework/${answerId}`, { method: "POST" });
}

export function suggestExamGrade(answerId: number) {
  return apiRequest<{ answerId: number; points: number; maxPoints: number; reason: string }>(`/api/ai/suggest/exam/${answerId}`, { method: "POST" });
}

export function getChapterMaterial(chapterId: number) {
  return apiRequest<ChapterMaterial>(`/api/ai/chapters/${chapterId}/material`);
}

export function uploadChapterMaterial(chapterId: number, file: File) {
  const form = new FormData();
  form.append("file", file);
  return apiUpload<ChapterMaterial>(`/api/ai/chapters/${chapterId}/material`, form, "POST");
}

export function chapterMaterialUrl(chapterId: number) {
  return apiBlobUrl(`/api/ai/chapters/${chapterId}/material/file`);
}

export function deleteChapterMaterial(chapterId: number) {
  return apiRequest<void>(`/api/ai/chapters/${chapterId}/material`, { method: "DELETE" });
}

// ---------- Module 11: support ----------

const supportArea = (asOwner: boolean) => (asOwner ? "/api/admin/support" : "/api/support");

export function listMySupport() {
  return apiRequest<SupportTicket[]>("/api/support/mine");
}

export function listSupportInbox(asOwner: boolean, closed: boolean | null, pageIndex: number) {
  return apiRequest<Paginated<SupportTicket>>(`${supportArea(asOwner)}/inbox${toQuery({ closed: closed === null ? null : String(closed), pageIndex })}`);
}

export function getSupportUnread(asOwner: boolean) {
  return apiRequest<{ count: number }>(`${supportArea(asOwner)}/unread`);
}

export function openSupportTicket(input: { target: "Teacher" | "Owner"; subject: string; text: string }) {
  return apiRequest<SupportThread>("/api/support", { method: "POST", body: input });
}

export function getSupportTicket(asOwner: boolean, ticketId: number) {
  return apiRequest<SupportThread>(`${supportArea(asOwner)}/${ticketId}`);
}

export function sendSupportMessage(asOwner: boolean, ticketId: number, text: string) {
  return apiRequest<SupportThread>(`${supportArea(asOwner)}/${ticketId}/messages`, { method: "POST", body: { text } });
}

export function closeSupportTicket(asOwner: boolean, ticketId: number) {
  return apiRequest<void>(`${supportArea(asOwner)}/${ticketId}/close`, { method: "POST" });
}

// ---------- Module 11: growth and one teacher's page ----------

export function getOwnerGrowth() {
  return apiRequest<OwnerGrowth>("/api/admin/dashboard/growth");
}

export function getOwnerTeacher(tenantId: number) {
  return apiRequest<OwnerTeacher>(`/api/admin/dashboard/teachers/${tenantId}`);
}

// ---------- Module 11: the owner's money ----------

export function getFinance(month: string) {
  return apiRequest<Finance>(`/api/admin/finance${toQuery({ month })}`);
}

export function addExpense(input: { date: string; title: string; amount: number }) {
  return apiRequest<Expense>("/api/admin/finance/expenses", { method: "POST", body: input });
}

export function deleteExpense(expenseId: number) {
  return apiRequest<void>(`/api/admin/finance/expenses/${expenseId}`, { method: "DELETE" });
}

// ---------- Module 8: WhatsApp to parents ----------

export function listMessagePlans() {
  return apiRequest<MessagePlan[]>("/api/admin/whatsapp/plans");
}

export function createMessagePlan(input: { name: string; price: number; messagesPerMonth: number; isActive: boolean }) {
  return apiRequest<MessagePlan>("/api/admin/whatsapp/plans", { method: "POST", body: input });
}

export function updateMessagePlan(planId: number, input: { name: string; price: number; messagesPerMonth: number; isActive: boolean }) {
  return apiRequest<MessagePlan>(`/api/admin/whatsapp/plans/${planId}`, { method: "PUT", body: input });
}

export function listMessageTeachers() {
  return apiRequest<MessageTeacher[]>("/api/admin/whatsapp/teachers");
}

export function activateMessagePlan(tenantId: number, planId: number, note: string | null) {
  return apiRequest<MessageTeacher>(`/api/admin/whatsapp/teachers/${tenantId}/activate`, { method: "POST", body: { planId, note } });
}

export function stopMessagePlan(tenantId: number) {
  return apiRequest<void>(`/api/admin/whatsapp/teachers/${tenantId}/stop`, { method: "POST" });
}

export function getWhatsApp() {
  return apiRequest<WhatsAppStatus>("/api/whatsapp");
}

export function saveWhatsAppSettings(settings: WhatsAppSettings) {
  return apiRequest<WhatsAppSettings>("/api/whatsapp/settings", { method: "PUT", body: settings });
}

export function listParentMessages(kind: string | null, status: string | null, pageIndex: number) {
  return apiRequest<Paginated<ParentMessage>>(`/api/whatsapp/messages${toQuery({ kind, status, pageIndex })}`);
}

// ---------- Module 7: points, leaderboards, analytics ----------

export function getLeaderboard(gradeLevel: number, term: boolean) {
  return apiRequest<Leaderboard>(`/api/points/leaderboard${toQuery({ gradeLevel, period: term ? "term" : "month" })}`);
}

export function getMyPoints(term: boolean) {
  return apiRequest<Leaderboard>(`/api/my/points${toQuery({ period: term ? "term" : "month" })}`);
}

export function getPointsSettings() {
  return apiRequest<PointsSettings>("/api/points/settings");
}

export function setPointsSettings(settings: PointsSettings) {
  return apiRequest<PointsSettings>("/api/points/settings", { method: "PUT", body: settings });
}

export function getAnalytics(month: string) {
  return apiRequest<Analytics>(`/api/analytics${toQuery({ month })}`);
}

// Module 6: the chatbot. Students use /api/my/chat, staff /api/ai/chat.
export function getMyChat() {
  return apiRequest<ChatHome>("/api/my/chat");
}

export function getMyChatThread(threadId: number) {
  return apiRequest<ChatThread>(`/api/my/chat/threads/${threadId}`);
}

export function startMyChat(input: StartChatInput) {
  return apiRequest<ChatThread>("/api/my/chat/threads", { method: "POST", body: input });
}

export function sendMyChat(threadId: number, text: string) {
  return apiRequest<ChatThread>(`/api/my/chat/threads/${threadId}/messages`, { method: "POST", body: { text } });
}

export function getStaffChat() {
  return apiRequest<ChatHome>("/api/ai/chat");
}

export function getStaffChatThread(threadId: number) {
  return apiRequest<ChatThread>(`/api/ai/chat/threads/${threadId}`);
}

export function startStaffChat(input: StartChatInput) {
  return apiRequest<ChatThread>("/api/ai/chat/threads", { method: "POST", body: input });
}

export function sendStaffChat(threadId: number, text: string) {
  return apiRequest<ChatThread>(`/api/ai/chat/threads/${threadId}/messages`, { method: "POST", body: { text } });
}

export function getChatSettings() {
  return apiRequest<{ dailyLimit: number }>("/api/ai/chat/settings");
}

export function setChatSettings(dailyLimit: number) {
  return apiRequest<{ dailyLimit: number }>("/api/ai/chat/settings", { method: "PUT", body: { dailyLimit } });
}

export function getAiStatus() {
  return apiRequest<AiStatus>("/api/ai/status");
}

// ---------- Module 5, phase 3: online exams (staff) ----------

export function listExams(groupId: number | null) {
  return apiRequest<Exam[]>(`/api/exams${toQuery({ groupId })}`);
}

export function createExam(input: ExamInput) {
  return apiRequest<Exam>("/api/exams", { method: "POST", body: input });
}

export function uploadExamPaper(file: File) {
  const form = new FormData();
  form.append("file", file);
  return apiUpload<{ id: number }>("/api/exams/papers", form, "POST");
}

export function examPaperUrl(examId: number) {
  return apiBlobUrl(`/api/exams/${examId}/paper`);
}

export function myExamPaperUrl(attemptId: number) {
  return apiBlobUrl(`/api/my/exams/attempts/${attemptId}/paper`);
}

export function deleteExam(examId: number) {
  return apiRequest<void>(`/api/exams/${examId}`, { method: "DELETE" });
}

export function getExamResults(examId: number) {
  return apiRequest<ExamResults>(`/api/exams/${examId}/results`);
}

export function getExamHonour(examId: number) {
  return apiRequest<HonourEntry[]>(`/api/exams/${examId}/honour`);
}

export function getExamAttempt(attemptId: number) {
  return apiRequest<AttemptReview>(`/api/exams/attempts/${attemptId}`);
}

export function gradeExamAnswer(answerId: number, points: number) {
  return apiRequest<AttemptReview>(`/api/exams/answers/${answerId}/grade`, { method: "PUT", body: { points } });
}

export function approveExamAttempt(attemptId: number) {
  return apiRequest<AttemptReview>(`/api/exams/attempts/${attemptId}/approve`, { method: "POST" });
}

// ---------- Module 5, phase 3: online exams (student) ----------

export function listMyExams() {
  return apiRequest<MyExamItem[]>("/api/my/exams");
}

export function startExam(examId: number) {
  return apiRequest<ExamSession>(`/api/my/exams/${examId}/start`, { method: "POST" });
}

export function getMyAttempt(attemptId: number) {
  return apiRequest<ExamSession>(`/api/my/exams/attempts/${attemptId}`);
}

export function saveExamAnswer(attemptId: number, questionId: number, answer: AnswerInput) {
  return apiRequest<ExamSession>(`/api/my/exams/attempts/${attemptId}/answers/${questionId}`, { method: "PUT", body: answer });
}

export function submitExam(attemptId: number) {
  return apiRequest<ExamSession>(`/api/my/exams/attempts/${attemptId}/submit`, { method: "POST" });
}

export function recordExamPage(attemptId: number, left: boolean) {
  return apiRequest<void>(`/api/my/exams/attempts/${attemptId}/page`, { method: "POST", body: { left } });
}

export function getMyExamHonour(examId: number) {
  return apiRequest<HonourEntry[]>(`/api/my/exams/${examId}/honour`);
}
