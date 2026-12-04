// The shapes of the data the API sends and receives.
// They mirror the C# classes in the ELearning.Shared project. Keep the two in sync.

export type LoginStatus = "Authenticated" | "TwoFactorRequired";

export type Role = "Teacher" | "Assistant" | "Student";

export interface Account {
  id: number;
  fullName: string;
  phoneNumber: string;
  isPlatformAdmin: boolean;
  username: string | null;
  email: string | null;
  // True when someone else chose the password: the website asks for a new one before anything else.
  mustChangePassword: boolean;
}

export interface Membership {
  tenantId: number;
  tenantSlug: string;
  tenantName: string;
  tenantLogoUrl: string | null;
  role: Role;
  // Assistants: what the teacher allows. Null for teachers and students.
  permissions: Permission[] | null;
}

// What a teacher can allow each assistant.
export type Permission = "Students" | "Groups" | "Attendance" | "Payments" | "ExtraColumns" | "Codes" | "Exams";
export const ALL_PERMISSIONS: Permission[] = ["Students", "Groups", "Attendance", "Payments", "ExtraColumns", "Codes", "Exams"];

export interface Session {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  account: Account;
  memberships: Membership[];
  activeMembership: Membership | null;
}

export interface LoginResponse {
  status: LoginStatus;
  challengeToken: string | null;
  // Where the login code was emailed, with hidden letters: "mo***@gmail.com".
  codeSentTo: string | null;
  session: Session | null;
}

export interface TenantBranding {
  slug: string;
  displayName: string;
  logoUrl: string | null;
  photoUrl: string | null;
  subject: string | null;
  bio: string | null;
}

export interface TenantProfile {
  userId: number;
  fullName: string;
  phoneNumber: string;
  role: Role;
}

export interface Tenant {
  id: number;
  slug: string;
  displayName: string;
  logoUrl: string | null;
  isActive: boolean;
  createdAt: string;
  teacherFullName: string | null;
  teacherPhoneNumber: string | null;
  teacherEmail: string | null;
  teacherUsername: string | null;
  customDomain: string | null;
}

export interface CreateTenantResponse {
  tenant: Tenant;
  // True when the phone already had an account with a password: it keeps its own username and password.
  existingAccount: boolean;
}

export interface AcademicTerm {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
}

// ---------- Teacher management ----------

export interface Paginated<T> {
  count: number;
  pageSize: number;
  pageIndex: number;
  data: T[];
}

export interface Center {
  id: number;
  name: string;
  address: string | null;
  groupCount: number;
}

export type DayName = "Sunday" | "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday";

export interface Schedule {
  dayOfWeek: DayName;
  // Times are sent as "16:00:00".
  startTime: string;
  endTime: string;
}

export interface Group {
  id: number;
  name: string;
  gradeLevel: number;
  centerId: number | null;
  centerName: string | null;
  isActive: boolean;
  studentCount: number;
  schedules: Schedule[];
}

export interface GroupInput {
  name: string;
  gradeLevel: number;
  centerId: number | null;
  schedules: Schedule[];
}

export interface Student {
  id: number;
  fullName: string;
  phoneNumber: string;
  email: string | null;
  groupId: number;
  groupName: string;
  gradeLevel: number;
  parentName: string;
  // Hidden digits when the viewer is an assistant.
  parentWhatsApp: string;
  parentConsent: boolean;
  hideFromHonorBoard: boolean;
  isActive: boolean;
  isActivated: boolean;
  // A device is linked (the student logged in). Only then can staff clear it.
  hasDevice: boolean;
  subscription: SubscriptionState;
  accessEndsAt: string | null;
  expiringSoon: boolean;
}

export interface StudentInput {
  // Required when adding (every login sends a code here). When editing, empty means "keep".
  email: string;
  fullName: string;
  phoneNumber: string;
  groupId: number;
  parentName: string;
  // Empty when editing means "keep the saved number".
  parentWhatsApp: string;
  parentConsent: boolean;
  hideFromHonorBoard: boolean;
}

export interface DeviceReset {
  // How many times this account's device was changed so far (there is no limit).
  totalResets: number;
}

export interface Assistant {
  id: number;
  fullName: string;
  phoneNumber: string;
  username: string | null;
  email: string | null;
  isActive: boolean;
  permissions: Permission[];
}

export interface CreateAssistantResponse {
  assistant: Assistant;
  existingAccount: boolean;
}

// A new teacher or assistant: the person logs in with these and must change the password at once.
export interface NewStaffInput {
  fullName: string;
  phoneNumber: string;
  email: string;
  username: string;
  password: string;
}

// The bell at the top of the page (teacher and assistants).
export interface StaffAlert {
  id: number;
  kind: "TwoDeviceLogin";
  studentId: number;
  studentName: string;
  studentPhone: string;
  groupName: string;
  createdAt: string;
}

export interface AuditLogEntry {
  id: number;
  userId: number;
  userName: string;
  action: string;
  entityName: string;
  entityId: string;
  details: string | null;
  createdAt: string;
}

// ---------- Subscription codes ----------

export type CodeKind = "FreeWeek" | "Subscription30";
export type CodeState = "Available" | "Redeemed" | "Expired" | "Revoked";
export type SubscriptionState = "NotActivated" | "Trial" | "Active" | "Expired";

export interface GeneratedBatch {
  batchId: number;
  type: CodeKind;
  durationDays: number;
  redeemBefore: string | null;
  codes: string[];
}

export interface CodeItem {
  id: number;
  code: string;
  type: CodeKind;
  durationDays: number;
  status: CodeState;
  batchId: number;
  batchNote: string | null;
  createdAt: string;
  redeemBefore: string | null;
  redeemedByName: string | null;
  redeemedByPhone: string | null;
  redeemedAtTeacher: string | null;
  redeemedAt: string | null;
  // The teacher this code was given to sell, and when the teacher's staff handed it out.
  assignedTeacher: string | null;
  handedOutAt: string | null;
  handedOutNote: string | null;
}

export interface CodeStats {
  type: CodeKind;
  total: number;
  available: number;
  redeemed: number;
  expired: number;
  revoked: number;
}

export interface SubscriptionStatus {
  status: SubscriptionState;
  endsAt: string | null;
  daysLeft: number;
  expiringSoon: boolean;
}

export interface RedeemResult {
  type: CodeKind;
  durationDays: number;
  startsAt: string;
  endsAt: string;
}
// ---------- Monthly tracking board (Module 4) ----------

export type AttendanceStatus = "Present" | "Late" | "Absent" | "MadeUp";
export type PaymentMode = "PerMonth" | "PerLesson";
export type BoardFilter = "Unpaid" | "AbsentThisWeek" | "NotDone" | "MissedHomework";

export interface AttendanceCell {
  // "2026-11-21"
  date: string;
  status: AttendanceStatus;
}

export interface BoardRow {
  studentId: number;
  fullName: string;
  phoneNumber: string;
  // Only dates that have a mark; a missing date is an empty cell.
  attendance: AttendanceCell[];
  isPaid: boolean;
  // Teachers paid per lesson: the paid lesson dates of this month.
  paidLessonDates: string[];
  doneColumnIds: number[];
  // The homework of each lesson that has one (staff with the "Exams" permission).
  homework: BoardHomeworkCell[];
}

export interface BoardHomeworkCell {
  date: string;
  state: "Upcoming" | "Open" | "Submitted" | "Approved" | "Missed";
  score: number | null;
  maxScore: number;
}

export interface Board {
  // What this user may see and change (an assistant: what the teacher allowed).
  canMarkAttendance: boolean;
  canSeePayments: boolean;
  canUseColumns: boolean;
  canSeeHomework: boolean;
  paymentMode: PaymentMode;
  // Students of other groups who made up a lesson in this group this month.
  guests: BoardGuest[];
  groupId: number;
  groupName: string;
  gradeLevel: number;
  year: number;
  month: number;
  // Egypt's date today, "2026-11-26".
  today: string;
  lessonDates: string[];
  columns: { id: number; name: string }[];
  totalStudents: number;
  rows: BoardRow[];
}

export interface TrackingColumn {
  id: number;
  name: string;
  gradeLevel: number | null;
  isArchived: boolean;
  createdAt: string;
  doneCount: number;
}

// ---------- Owner's dashboard ----------

export interface WeekCount {
  weekStart: string;
  count: number;
}

export interface DashboardOverview {
  teachers: number;
  activeTeachers: number;
  assistants: number;
  students: number;
  newStudentsThisWeek: number;
  activeSubscriptions: number;
  endedSubscriptions: number;
  notActivated: number;
  codesAvailable: number;
  freeWeekCodesUsed: number;
  paidCodesUsed: number;
  expectedIncome: number;
  monthlyFee: number;
  newStudentsByWeek: WeekCount[];
  unreachableTeachers: string[];
}

export interface DashboardTeacher {
  tenantId: number;
  displayName: string;
  slug: string;
  isActive: boolean;
  teacherName: string | null;
  teacherUsername: string | null;
  teacherLastLoginAt: string | null;
  assistants: number;
  students: number;
  activeSubscriptions: number;
  groups: number | null;
  freeWeekCodesUsed: number;
  paidCodesUsed: number;
  expectedIncome: number;
}

export interface LockedAccount {
  accountId: number;
  fullName: string;
  phoneNumber: string;
  lockedAt: string;
  lockedUntil: string | null;
  teachers: string[];
}

export interface PlatformAction {
  id: number;
  accountName: string | null;
  action: string;
  entityName: string;
  entityId: string;
  details: string | null;
  createdAt: string;
}

export interface DashboardSecurity {
  deviceLocks: LockedAccount[];
  passwordLocks: LockedAccount[];
  recentActions: PlatformAction[];
}

export interface BoardGuest {
  studentId: number;
  fullName: string;
  groupName: string;
  date: string;
  forDate: string;
}

export interface MakeUpCandidate {
  studentId: number;
  fullName: string;
  phoneNumber: string;
  groupName: string;
}

export interface ScanResult {
  studentId: number;
  fullName: string;
  status: AttendanceStatus;
  alreadyMarked: boolean;
}

export interface StudentCard {
  studentId: number;
  fullName: string;
  groupName: string;
  gradeLevel: number;
  cardCode: string;
}

export interface TeacherSettings {
  paymentMode: PaymentMode | null;
}

// ---------- Sign-up on the teacher's link ----------

export interface PublicGroup {
  id: number;
  name: string;
  gradeLevel: number;
  centerName: string | null;
  lessonTimes: string[];
}

export interface JoinForm {
  fullName: string;
  phoneNumber: string;
  email: string;
  parentName: string;
  parentWhatsApp: string;
  parentConsent: boolean;
  gradeLevel: number;
  preferredGroupId: number | null;
}

export interface JoinRequest {
  id: number;
  fullName: string;
  phoneNumber: string;
  email: string;
  parentName: string;
  parentWhatsApp: string;
  parentConsent: boolean;
  gradeLevel: number;
  preferredGroupId: number | null;
  preferredGroupName: string | null;
  createdAt: string;
}

// ---------- Teacher profile ----------

export interface TeacherProfile {
  slug: string;
  displayName: string;
  subject: string | null;
  bio: string | null;
  logoUrl: string | null;
  photoUrl: string | null;
  customDomain: string | null;
}

// ---------- The teacher's codes to sell ----------

export interface TeacherCodeStats {
  assigned: number;
  available: number;
  handedOut: number;
  redeemed: number;
}

// ---------- Module 5: chapters, topics and the question bank ----------

export interface Topic {
  id: number;
  name: string;
  sortOrder: number;
  isArchived: boolean;
  questionCount: number;
}

export interface Chapter {
  id: number;
  name: string;
  gradeLevel: number;
  sortOrder: number;
  isArchived: boolean;
  questionCount: number;
  topics: Topic[];
}

export type QuestionKind = "MultipleChoice" | "TrueFalse" | "Written" | "Photo";
export const QUESTION_KINDS: QuestionKind[] = ["MultipleChoice", "TrueFalse", "Written", "Photo"];
export type Difficulty = "Easy" | "Medium" | "Hard";
export const DIFFICULTIES: Difficulty[] = ["Easy", "Medium", "Hard"];

export interface QuestionChoice {
  text: string;
  isCorrect: boolean;
}

export interface Question {
  id: number;
  gradeLevel: number;
  chapterId: number;
  chapterName: string;
  topicId: number | null;
  topicName: string | null;
  type: QuestionKind;
  difficulty: Difficulty;
  // Equations are written in LaTeX between ( and ).
  text: string;
  imageId: number | null;
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  points: number;
  isArchived: boolean;
  createdAt: string;
  choices: QuestionChoice[];
}

export interface QuestionInput {
  chapterId: number;
  topicId: number | null;
  type: QuestionKind;
  difficulty: Difficulty;
  text: string;
  imageId: number | null;
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  points: number;
  choices: QuestionChoice[];
}

// ---------- Module 6: AI packages ----------

export interface AiPlan {
  id: number;
  name: string;
  price: number;
  questionsPerMonth: number;
  gradingsPerMonth: number;
  isActive: boolean;
  activeTeachers: number;
}

export interface AiPlanInput {
  name: string;
  price: number;
  questionsPerMonth: number;
  gradingsPerMonth: number;
  isActive: boolean;
}

export interface AiPeriod {
  id: number;
  planName: string;
  price: number;
  startsAt: string;
  endsAt: string;
  questionsLimit: number;
  questionsUsed: number;
  gradingsLimit: number;
  gradingsUsed: number;
  source: "Owner" | "Paymob";
  note: string | null;
}

export interface AiTeacher {
  tenantId: number;
  displayName: string;
  slug: string;
  current: AiPeriod | null;
}

// ---------- Module 11: support ----------

export interface SupportTicket {
  id: number;
  subject: string;
  target: "Teacher" | "Owner";
  isClosed: boolean;
  unread: boolean;
  lastMessageAt: string;
  openedByName: string;
  openedByRole: Role;
  tenantName: string;
}

export interface SupportThread extends SupportTicket {
  isMine: boolean;
  messages: { id: number; authorName: string; fromOpener: boolean; text: string; at: string }[];
}

// ---------- Module 11: growth and one teacher's page ----------

export interface GrowthMonth {
  month: string;
  newStudents: number;
  paidCodes: number;
}

export interface OwnerGrowth {
  months: GrowthMonth[];
  alerts: { tenantId: number; displayName: string; kind: "Questions" | "Gradings" | "Messages"; planName: string; used: number; limit: number; endsAt: string }[];
}

export interface OwnerPackage {
  planName: string;
  price: number;
  endsAt: string;
  questionsUsed: number;
  questionsLimit: number;
  gradingsUsed: number;
  gradingsLimit: number;
  messagesUsed: number;
  messagesLimit: number;
}

export interface OwnerStudent {
  accountId: number;
  fullName: string;
  phoneNumber: string;
  groupName: string;
  isActive: boolean;
  accessEndsAt: string | null;
  hasDevice: boolean;
  deviceLocked: boolean;
}

export interface OwnerTeacher {
  tenantId: number;
  displayName: string;
  slug: string;
  isActive: boolean;
  joinedAt: string;
  teacherName: string | null;
  teacherUsername: string | null;
  teacherPhone: string | null;
  lastLoginAt: string | null;
  students: number;
  activeSubscriptions: number;
  endedSubscriptions: number;
  notActivated: number;
  assistants: string[];
  codesGiven: number;
  codesLeft: number;
  paidCodesUsed: number;
  income: number;
  aiPackage: OwnerPackage | null;
  whatsAppPackage: OwnerPackage | null;
  months: GrowthMonth[];
  groups: { name: string; gradeLevel: number; students: number; activeSubscriptions: number }[] | null;
  studentList: OwnerStudent[];
}

// ---------- Module 11: the owner's money ----------

export interface Expense {
  id: number;
  date: string;
  title: string;
  amount: number;
}

export interface Finance {
  month: string;
  paidCodes: number;
  income: number;
  expenses: number;
  net: number;
  months: { month: string; income: number; expenses: number; net: number }[];
  teachers: { tenantId: number; displayName: string; students: number; newStudents: number; paidCodes: number; income: number }[];
  expenseList: Expense[];
}

// ---------- Module 8: WhatsApp to parents ----------

export interface MessagePlan {
  id: number;
  name: string;
  price: number;
  messagesPerMonth: number;
  isActive: boolean;
  activeTeachers: number;
}

export interface MessagePeriod {
  id: number;
  planName: string;
  price: number;
  startsAt: string;
  endsAt: string;
  messagesLimit: number;
  messagesUsed: number;
  source: string;
  note: string | null;
}

export interface MessageTeacher {
  tenantId: number;
  displayName: string;
  slug: string;
  current: MessagePeriod | null;
}

export interface WhatsAppSettings {
  number: string | null;
  sendAbsence: boolean;
  sendMissedHomework: boolean;
  sendExamGrade: boolean;
  sendMonthlyReport: boolean;
  reportDay: number;
}

export interface WhatsAppStatus {
  current: MessagePeriod | null;
  settings: WhatsAppSettings;
  notSentThisMonth: number;
  sentThisMonth: number;
}

export interface ParentMessage {
  id: number;
  at: string;
  studentName: string;
  kind: "Absence" | "MissedHomework" | "ExamGrade" | "MonthlyReport";
  status: "Sent" | "Failed" | "NoPackage" | "NoNumber";
  toNumber: string;
  text: string;
}

// ---------- Module 7: points, leaderboards, analytics ----------

export interface PointsSettings {
  attendancePoints: number;
  homeworkOnTimePoints: number;
  homeworkMarkPoints: number;
  examMarkPoints: number;
  followUpAbsencesInARow: number;
  followUpMissedHomeworks: number;
  followUpGradePercent: number;
}

export interface LeaderEntry {
  rank: number;
  studentId: number;
  studentName: string;
  groupName: string;
  points: number;
}

export interface Leaderboard {
  period: "Month" | "Term";
  from: string;
  to: string;
  gradeLevel: number;
  top: LeaderEntry[];
  groups: { groupId: number; groupName: string; top: LeaderEntry[] }[];
  me: { rank: number; of: number; points: number; groupRank: number; groupOf: number } | null;
}

export interface Analytics {
  month: string;
  paymentMode: "PerMonth" | "PerLesson" | null;
  attendance: { groupId: number; groupName: string; lessons: number; present: number; late: number; absent: number; madeUp: number; rate: number }[];
  mostAbsent: { studentId: number; studentName: string; groupName: string; count: number }[];
  money: { groupId: number; groupName: string; students: number; paid: number; unpaid: number }[];
  unpaid: { studentId: number; studentName: string; groupName: string; count: number }[];
  grades: { groupId: number; groupName: string; homeworkAverage: number | null; examAverage: number | null }[];
  weakQuestions: { questionId: number; text: string; chapterName: string | null; topicName: string | null; answers: number; rate: number }[];
  weakTopics: { name: string; answers: number; rate: number }[];
  followUp: { studentId: number; studentName: string; groupName: string; absencesInARow: number; missedHomeworks: number; gradesDropped: boolean }[];
}

// Module 6 (A11–A15): the chatbot.
export type ChatKind = "Lesson" | "Mistake" | "TeacherHelper";

export interface ChatThread {
  id: number;
  kind: ChatKind;
  title: string;
  chapterId: number | null;
  messages: { fromUser: boolean; text: string; at: string }[];
}

export interface ChatHome {
  dailyLimit: number;
  usedToday: number;
  chapters: { chapterId: number; name: string }[];
  threads: { id: number; kind: ChatKind; title: string; lastAt: string }[];
}

export interface StartChatInput {
  kind: ChatKind;
  chapterId?: number | null;
  homeworkAnswerId?: number | null;
  examAnswerId?: number | null;
}

export interface ChapterMaterial {
  chapterId: number;
  fileName: string;
  sizeBytes: number;
  uploadedAt: string;
}

export interface AiStatus {
  current: AiPeriod | null;
  people: { accountId: number; fullName: string; questions: number; gradings: number; isStudents: boolean }[];
}

// E2: questions read from a Word or Excel file, before saving.
export interface ImportedQuestion {
  row: number;
  text: string;
  type: QuestionKind | null;
  topicName: string | null;
  question: QuestionInput | null;
  problems: string[];
}

export interface ImportPreview {
  rows: ImportedQuestion[];
  ready: number;
  truncated: boolean;
}

// ---------- Module 5, phase 2: homework ----------

export type HomeworkState = "Upcoming" | "Open" | "Submitted" | "Approved" | "Missed";

export interface HomeworkTarget {
  targetId: number;
  groupId: number;
  groupName: string;
  lessonDate: string;
  opensAt: string;
  closesAt: string;
  students: number;
  submitted: number;
  approved: number;
  waiting: number;
}

export interface Homework {
  id: number;
  title: string;
  gradeLevel: number;
  closeHoursBefore: number;
  questionCount: number;
  maxScore: number;
  quizQuestionCount: number;
  quizPassPercent: number;
  quizMaxAttempts: number;
  createdAt: string;
  targets: HomeworkTarget[];
}

export interface HomeworkInput {
  title: string;
  lessonDate: string;
  groupIds: number[];
  closeHoursBefore: number;
  questionIds: number[];
  quizQuestionCount: number;
  quizPassPercent: number;
  quizMaxAttempts: number;
}

export interface SubmissionRow {
  studentId: number;
  studentName: string;
  submissionId: number | null;
  state: HomeworkState;
  submittedAt: string | null;
  score: number | null;
  maxScore: number;
  ungraded: number;
  quizPassed: boolean | null;
  quizAttempts: number;
  extendedUntil: string | null;
}

export interface TargetSubmissions {
  targetId: number;
  homeworkId: number;
  title: string;
  groupName: string;
  lessonDate: string;
  opensAt: string;
  closesAt: string;
  rows: SubmissionRow[];
}

export interface AnswerReview {
  questionId: number;
  answerId: number | null;
  type: QuestionKind;
  text: string;
  imageId: number | null;
  points: number;
  choices: QuestionChoice[];
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  choiceNumber: number | null;
  trueFalse: boolean | null;
  answerText: string | null;
  photoId: number | null;
  awardedPoints: number | null;
  gradedAutomatically: boolean;
  // Module 6 (A10): staff only.
  aiPoints?: number | null;
  aiReason?: string | null;
}

export interface SubmissionReview {
  submissionId: number;
  targetId: number;
  title: string;
  studentName: string;
  state: HomeworkState;
  submittedAt: string | null;
  score: number | null;
  maxScore: number;
  answers: AnswerReview[];
}

export interface MyHomeworkItem {
  targetId: number;
  title: string;
  lessonDate: string;
  opensAt: string;
  closesAt: string;
  state: HomeworkState;
  questionCount: number;
  answered: number;
  score: number | null;
  maxScore: number;
  quiz: QuizStatus | null;
  lockedBy: HomeworkLock | null;
}

export interface QuizStatus {
  questionCount: number;
  passPercent: number;
  maxAttempts: number;
  attemptsUsed: number;
  passed: boolean;
  bestPercent: number | null;
  canTry: boolean;
}

export interface HomeworkLock {
  targetId: number;
  title: string;
}

export interface QuizQuestion {
  questionId: number;
  type: QuestionKind;
  text: string;
  imageId: number | null;
  choices: string[];
  choiceNumber: number | null;
  trueFalse: boolean | null;
  correctChoiceNumber: number | null;
  correctAnswer: boolean | null;
  isCorrect: boolean | null;
}

export interface Quiz {
  attemptId: number;
  attemptNumber: number;
  maxAttempts: number;
  passPercent: number;
  questions: QuizQuestion[];
}

export interface QuizResult {
  attemptNumber: number;
  score: number;
  maxScore: number;
  passed: boolean;
  attemptsLeft: number;
  questions: QuizQuestion[];
}

export interface MyQuestion {
  questionId: number;
  answerId?: number | null;
  type: QuestionKind;
  text: string;
  imageId: number | null;
  points: number;
  choices: string[];
  choiceNumber: number | null;
  trueFalse: boolean | null;
  answerText: string | null;
  photoId: number | null;
  correctChoiceNumber: number | null;
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  awardedPoints: number | null;
}

export interface MyHomework {
  targetId: number;
  title: string;
  closesAt: string;
  state: HomeworkState;
  canAnswer: boolean;
  score: number | null;
  maxScore: number;
  quiz: QuizStatus | null;
  lockedBy: HomeworkLock | null;
  questions: MyQuestion[];
}

export interface AnswerInput {
  choiceNumber?: number | null;
  trueFalse?: boolean | null;
  text?: string | null;
  photoId?: number | null;
}

// ---------- Module 5, phase 3: online exams ----------

export type ExamTimingKind = "FixedTime" | "Window";
export type ExamPhase = "Upcoming" | "Running" | "Ended";

export interface ExamQuestionInput {
  questionId: number;
  points: number | null;
}

export interface ExamRuleInput {
  chapterId: number;
  topicId: number | null;
  difficulty: Difficulty;
  count: number;
  pointsEach: number;
}

// E2: one box of a PDF exam's answer sheet.
export interface AnswerSheetItem {
  type: QuestionKind;
  choiceCount: number;
  correctChoice: number | null;
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  points: number;
}

export interface ExamInput {
  title: string;
  groupIds: number[];
  timing: ExamTimingKind;
  startsAt: string;
  endsAt: string | null;
  durationMinutes: number;
  maxAttempts: number;
  shuffleQuestions: boolean;
  shuffleChoices: boolean;
  questions: ExamQuestionInput[];
  rules: ExamRuleInput[];
  paperId: number | null;
  answerSheet: AnswerSheetItem[];
}

export interface Exam {
  id: number;
  title: string;
  gradeLevel: number;
  timing: ExamTimingKind;
  startsAt: string;
  endsAt: string;
  durationMinutes: number;
  maxAttempts: number;
  shuffleQuestions: boolean;
  shuffleChoices: boolean;
  randomQuestions: boolean;
  hasPaper: boolean;
  questionCount: number;
  maxScore: number;
  phase: ExamPhase;
  groups: { groupId: number; groupName: string }[];
  students: number;
  submitted: number;
  waiting: number;
}

export interface ExamResultRow {
  studentId: number;
  studentName: string;
  groupName: string;
  state: HomeworkState;
  attemptId: number | null;
  attempts: number;
  score: number | null;
  maxScore: number;
  ungraded: number;
  leftPageCount: number;
  timedOut: boolean;
}

export interface ExamResults {
  exam: Exam;
  rows: ExamResultRow[];
}

export interface AttemptReview {
  attemptId: number;
  examId: number;
  title: string;
  studentName: string;
  attemptNumber: number;
  state: HomeworkState;
  startedAt: string;
  submittedAt: string | null;
  timedOut: boolean;
  score: number | null;
  maxScore: number;
  leftPageCount: number;
  leftAt: string[];
  answers: AnswerReview[];
}

export interface HonourEntry {
  rank: number;
  studentName: string;
  score: number;
  maxScore: number;
}

export interface MyExamItem {
  examId: number;
  title: string;
  timing: ExamTimingKind;
  startsAt: string;
  endsAt: string;
  durationMinutes: number;
  questionCount: number;
  maxScore: number;
  state: HomeworkState;
  attemptsUsed: number;
  maxAttempts: number;
  canStart: boolean;
  openAttemptId: number | null;
  lastAttemptId: number | null;
  bestScore: number | null;
}

export interface ExamSessionQuestion {
  questionId: number;
  answerId: number;
  type: QuestionKind;
  text: string;
  imageId: number | null;
  points: number;
  choices: { number: number; text: string }[];
  choiceNumber: number | null;
  trueFalse: boolean | null;
  answerText: string | null;
  photoId: number | null;
  correctChoiceNumber: number | null;
  correctAnswer: boolean | null;
  modelAnswer: string | null;
  awardedPoints: number | null;
}

export interface ExamSession {
  attemptId: number;
  examId: number;
  title: string;
  attemptNumber: number;
  maxAttempts: number;
  state: HomeworkState;
  canAnswer: boolean;
  deadlineAt: string;
  serverNow: string;
  score: number | null;
  maxScore: number;
  hasPaper: boolean;
  questions: ExamSessionQuestion[];
}
