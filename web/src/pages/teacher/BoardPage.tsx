import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import type { AttendanceStatus, Board, BoardFilter, BoardRow, TrackingColumn } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { SelectField, useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import {
  attendanceOn,
  isFutureDate,
  nextAttendance,
  parseMonthValue,
  shiftMonth,
  summarizeLesson,
  toMonthValue,
  withAttendance,
  withColumnDone,
  withLessonPaid,
  withPaid,
} from "./boardLogic";
import { MakeUpDialog, ScanDialog } from "./boardDialogs";
import { GRADE_LEVELS, can, teacherNavItems } from "./teacherNav";

const STATUS_SYMBOL: Record<AttendanceStatus, string> = { Present: "✓", Late: "⏱", Absent: "✗", MadeUp: "↺" };
// Homework under a lesson: open, handed in, graded (the score), or not handed in.
const HOMEWORK_SYMBOL: Record<string, string> = { Open: "و…", Submitted: "و✓", Approved: "و✓", Missed: "و✗" };

// The filter box holds one text value: "", "Unpaid", "AbsentThisWeek" or "NotDone:<column id>".
function readFilter(value: string): { filter: BoardFilter | null; columnId: number | null } {
  if (value.startsWith("NotDone:")) {
    return { filter: "NotDone", columnId: Number(value.slice("NotDone:".length)) };
  }
  return { filter: value === "" ? null : (value as BoardFilter), columnId: null };
}

// The assistant's monthly board: one group and one month.
// Each cell changes with one click; the change shows at once and is undone if the server refuses it.
export function BoardPage() {
  const { t, errorMessage, language } = useI18n();
  const { session } = useAuth();

  const now = new Date();
  const [groupId, setGroupId] = useState<number | null>(null);
  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() + 1);
  const [filterValue, setFilterValue] = useState("");
  const [searchText, setSearchText] = useState("");
  const [search, setSearch] = useState("");

  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(searchText.trim()), 350);
    return () => window.clearTimeout(timer);
  }, [searchText]);

  const loadGroups = useCallback(() => api.listGroups(false), []);
  const groups = useLoad(loadGroups);

  // Start with the first group as soon as the groups arrive.
  useEffect(() => {
    if (groupId === null && groups.data && groups.data.length > 0) {
      setGroupId(groups.data[0].id);
    }
  }, [groups.data, groupId]);

  const { filter, columnId } = readFilter(filterValue);
  const loadBoard = useCallback(
    () => (groupId === null ? Promise.resolve(null) : api.getBoard({ groupId, year, month, filter, columnId, search })),
    [groupId, year, month, filter, columnId, search],
  );
  const board = useLoad<Board | null>(loadBoard);

  // The filters and search in use right now (read after a save finishes, so it must not be an old copy).
  const hasFiltersRef = useRef(false);
  hasFiltersRef.current = filterValue !== "" || search !== "";

  // The rows on screen. They change at once on a click, before the server answers.
  const [rows, setRows] = useState<BoardRow[]>([]);
  useEffect(() => {
    setRows(board.data?.rows ?? []);
  }, [board.data]);

  // Cells waiting for the server. A cell is locked until its answer arrives, so fast double clicks
  // cannot reach the server in the wrong order.
  const [saving, setSaving] = useState<Set<string>>(new Set());
  const [actionError, setActionError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);
  const [closingDate, setClosingDate] = useState<string | null>(null);
  const [closeBusy, setCloseBusy] = useState(false);
  const [showColumns, setShowColumns] = useState(false);
  const [showScan, setShowScan] = useState(false);
  const [showMakeUp, setShowMakeUp] = useState(false);

  if (!session?.activeMembership) {
    return null;
  }

  function formatLessonDate(date: string, weekday: "short" | "long") {
    return new Date(`${date}T00:00:00Z`).toLocaleDateString(language === "ar" ? "ar-EG" : "en-GB", {
      weekday,
      day: "numeric",
      month: "numeric",
      timeZone: "UTC",
    });
  }

  // Shows the change, sends it, and puts the old row back if the server refuses.
  async function change(key: string, studentId: number, update: (row: BoardRow) => BoardRow, send: () => Promise<void>) {
    const before = rows.find((row) => row.studentId === studentId);
    if (!before || saving.has(key)) {
      return;
    }

    setActionError(null);
    setRows((current) => current.map((row) => (row.studentId === studentId ? update(row) : row)));
    setSaving((current) => new Set(current).add(key));
    try {
      await send();
      // A filter ("who has not paid") may have been asked for while this click was still being saved,
      // and the server then answered with the old state. Ask again now that the click is saved.
      if (hasFiltersRef.current) {
        board.reload();
      }
    } catch (error) {
      setRows((current) => current.map((row) => (row.studentId === studentId ? before : row)));
      setActionError(errorMessage(error));
    } finally {
      setSaving((current) => {
        const next = new Set(current);
        next.delete(key);
        return next;
      });
    }
  }

  function clickAttendance(row: BoardRow, date: string) {
    const status = nextAttendance(attendanceOn(row, date));
    void change(`a:${row.studentId}:${date}`, row.studentId, (r) => withAttendance(r, date, status), () =>
      api.setAttendance(row.studentId, date, status),
    );
  }

  function clickPaid(row: BoardRow) {
    const isPaid = !row.isPaid;
    void change(`p:${row.studentId}`, row.studentId, (r) => withPaid(r, isPaid), () =>
      api.setPayment(row.studentId, year, month, isPaid),
    );
  }

  // Teachers paid per lesson: the small tick under each attendance cell.
  function clickLessonPaid(row: BoardRow, date: string) {
    const isPaid = !row.paidLessonDates.includes(date);
    void change(`l:${row.studentId}:${date}`, row.studentId, (r) => withLessonPaid(r, date, isPaid), () =>
      api.setLessonPayment(row.studentId, date, isPaid),
    );
  }

  async function removeGuest(studentId: number, date: string) {
    setActionError(null);
    try {
      await api.removeMakeUp(studentId, date);
      setToast(t("makeUp.removed"));
      board.reload();
    } catch (error) {
      setActionError(errorMessage(error));
    }
  }

  function clickColumn(row: BoardRow, id: number) {
    const isDone = !row.doneColumnIds.includes(id);
    void change(`c:${row.studentId}:${id}`, row.studentId, (r) => withColumnDone(r, id, isDone), () =>
      api.setColumnDone(row.studentId, id, isDone),
    );
  }

  async function confirmCloseLesson() {
    if (groupId === null || closingDate === null) {
      return;
    }
    setCloseBusy(true);
    setActionError(null);
    try {
      const result = await api.closeLesson(groupId, closingDate);
      setToast(t("board.closed", { count: String(result.markedAbsent) }));
      board.reload();
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setCloseBusy(false);
      setClosingDate(null);
    }
  }

  function moveMonth(by: number) {
    const next = shiftMonth(year, month, by);
    setYear(next.year);
    setMonth(next.month);
  }

  const data = board.data;
  const hasGroups = (groups.data?.length ?? 0) > 0;
  const hasFilters = filterValue !== "" || search !== "";
  const statusLabel = (status: AttendanceStatus | null) => t(`board.status.${status ?? "empty"}` as TranslationKey);
  const member = session.activeMembership;
  const mayAttend = can(member, "Attendance");
  const perLesson = data?.paymentMode === "PerLesson";
  const showMonthPaid = (data?.canSeePayments ?? false) && !perLesson;
  const showLessonPaid = (data?.canSeePayments ?? false) && perLesson;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={t("board.title")}
        subtitle={t("board.subtitle")}
        action={
          <div className="row-actions">
            {mayAttend && groupId !== null && (
              <Button onClick={() => setShowScan(true)}>{t("scan.button")}</Button>
            )}
            {mayAttend && groupId !== null && (
              <Button variant="secondary" onClick={() => setShowMakeUp(true)}>
                {t("makeUp.button")}
              </Button>
            )}
            {groupId !== null && (can(member, "Students") || mayAttend) && (
              <a className="btn btn-secondary" href={`/cards?groupId=${groupId}`} target="_blank" rel="noreferrer">
                {t("cards.button")}
              </a>
            )}
            {can(member, "ExtraColumns") && (
              <Button variant="secondary" onClick={() => setShowColumns(true)}>
                {t("board.columns")}
              </Button>
            )}
          </div>
        }
      />

      {actionError && <Alert>{actionError}</Alert>}
      {groups.error !== null && <ErrorState message={errorMessage(groups.error)} onRetry={groups.reload} />}
      {groups.data !== null && !hasGroups && <Alert kind="info">{t("board.needGroup")}</Alert>}

      {hasGroups && (
        <section className="card">
          <div className="toolbar">
            <select
              className="input"
              aria-label={t("students.group")}
              value={groupId ?? ""}
              onChange={(event) => {
                setGroupId(Number(event.target.value));
                // A custom column may not exist for the other group's grade, so start that group unfiltered.
                if (filterValue.startsWith("NotDone:")) {
                  setFilterValue("");
                }
              }}
            >
              {(groups.data ?? []).map((group) => (
                <option key={group.id} value={group.id}>
                  {group.name} ({t(`grade.${group.gradeLevel}` as TranslationKey)})
                </option>
              ))}
            </select>

            <div className="month-picker">
              <Button variant="ghost" onClick={() => moveMonth(-1)} aria-label={t("board.previousMonth")}>
                ‹
              </Button>
              <input
                className="input"
                type="month"
                aria-label={t("board.month")}
                value={toMonthValue(year, month)}
                onChange={(event) => {
                  const parsed = parseMonthValue(event.target.value);
                  if (parsed) {
                    setYear(parsed.year);
                    setMonth(parsed.month);
                  }
                }}
              />
              <Button variant="ghost" onClick={() => moveMonth(1)} aria-label={t("board.nextMonth")}>
                ›
              </Button>
            </div>

            <select className="input" aria-label={t("board.filter")} value={filterValue} onChange={(event) => setFilterValue(event.target.value)}>
              <option value="">{t("board.filter.all")}</option>
              {data?.canSeePayments !== false && <option value="Unpaid">{t("board.filter.Unpaid")}</option>}
              <option value="AbsentThisWeek">{t("board.filter.AbsentThisWeek")}</option>
              {data?.canSeeHomework && <option value="MissedHomework">{t("board.filter.MissedHomework")}</option>}
              {(data?.columns ?? []).map((column) => (
                <option key={column.id} value={`NotDone:${column.id}`}>
                  {t("board.filter.NotDone", { column: column.name })}
                </option>
              ))}
            </select>

            <input
              className="input"
              type="search"
              aria-label={t("common.search")}
              placeholder={t("students.searchPlaceholder")}
              value={searchText}
              onChange={(event) => setSearchText(event.target.value)}
            />
          </div>

          {board.error !== null && <ErrorState message={errorMessage(board.error)} onRetry={board.reload} />}
          {board.error === null && data === null && <SkeletonRows />}

          {data && data.totalStudents === 0 && <EmptyState message={t("board.noStudents")} />}
          {data && data.totalStudents > 0 && rows.length === 0 && <EmptyState message={t("board.noMatch")} />}

          {data && rows.length > 0 && (
            <>
              <p className="muted small">
                {hasFilters
                  ? t("board.countFiltered", { shown: String(rows.length), total: String(data.totalStudents) })
                  : t("students.count", { count: String(data.totalStudents) })}
                {" · "}
                {t("board.legend")}
              </p>
              <div className="table-wrap">
                <table className="table board-table">
                  <thead>
                    <tr>
                      <th scope="col" className="board-name">{t("students.name")}</th>
                      {data.lessonDates.map((date) => (
                        <th key={date} scope="col" className="board-date">
                          <span>{formatLessonDate(date, "short")}</span>
                          {data.canMarkAttendance && !isFutureDate(date, data.today) && (
                            <button
                              type="button"
                              className="link-button small"
                              onClick={() => setClosingDate(date)}
                              aria-label={t("board.closeLessonOn", { date: formatLessonDate(date, "long") })}
                            >
                              {t("board.closeLesson")}
                            </button>
                          )}
                        </th>
                      ))}
                      {showMonthPaid && <th scope="col">{t("board.paid")}</th>}
                      {data.columns.map((column) => (
                        <th key={column.id} scope="col">{column.name}</th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((row) => (
                      <tr key={row.studentId}>
                        <th scope="row" className="board-name">
                          {row.fullName}
                          <div className="muted small" dir="ltr">
                            {row.phoneNumber}
                          </div>
                        </th>
                        {data.lessonDates.map((date) => {
                          const status = attendanceOn(row, date);
                          const future = isFutureDate(date, data.today);
                          return (
                            <td key={date} className="board-cell">
                              <button
                                type="button"
                                className={`cell-button cell-${status ?? "empty"}`}
                                data-date={date}
                                disabled={future || !data.canMarkAttendance || status === "MadeUp" || saving.has(`a:${row.studentId}:${date}`)}
                                onClick={() => clickAttendance(row, date)}
                                aria-label={t("board.cellLabel", {
                                  name: row.fullName,
                                  date: formatLessonDate(date, "long"),
                                  status: statusLabel(status),
                                })}
                                title={statusLabel(status)}
                              >
                                {status ? STATUS_SYMBOL[status] : "·"}
                              </button>
                              {(() => {
                                const homework = row.homework.find((cell) => cell.date === date);
                                if (!homework || homework.state === "Upcoming") return null;
                                const label = t(`homework.state.${homework.state}` as TranslationKey);
                                return (
                                  <span className={`cell-homework hw-${homework.state.toLowerCase()}`} title={`${t("board.homework")}: ${label}`} aria-label={t("board.homeworkLabel", { name: row.fullName, state: label })}>
                                    {homework.score !== null ? `${homework.score}/${homework.maxScore}` : HOMEWORK_SYMBOL[homework.state]}
                                  </span>
                                );
                              })()}
                              {showLessonPaid && (
                                <button
                                  type="button"
                                  className={`cell-pay ${row.paidLessonDates.includes(date) ? "cell-pay-done" : ""}`}
                                  disabled={saving.has(`l:${row.studentId}:${date}`)}
                                  aria-pressed={row.paidLessonDates.includes(date)}
                                  aria-label={t("board.lessonPaidLabel", { name: row.fullName, date: formatLessonDate(date, "long") })}
                                  title={row.paidLessonDates.includes(date) ? t("board.paidYes") : t("board.paidNo")}
                                  onClick={() => clickLessonPaid(row, date)}
                                >
                                  {row.paidLessonDates.includes(date) ? "ج✓" : "ج"}
                                </button>
                              )}
                            </td>
                          );
                        })}
                        {showMonthPaid && (
                        <td className="board-cell">
                          <button
                            type="button"
                            className={`cell-button cell-wide ${row.isPaid ? "cell-done" : "cell-empty"}`}
                            disabled={saving.has(`p:${row.studentId}`)}
                            aria-pressed={row.isPaid}
                            aria-label={t("board.paidLabel", { name: row.fullName })}
                            onClick={() => clickPaid(row)}
                          >
                            {row.isPaid ? t("board.paidYes") : t("board.paidNo")}
                          </button>
                        </td>
                        )}
                        {data.columns.map((column) => {
                          const done = row.doneColumnIds.includes(column.id);
                          return (
                            <td key={column.id} className="board-cell">
                              <button
                                type="button"
                                className={`cell-button ${done ? "cell-done" : "cell-empty"}`}
                                disabled={saving.has(`c:${row.studentId}:${column.id}`)}
                                aria-pressed={done}
                                aria-label={t("board.columnLabel", { column: column.name, name: row.fullName })}
                                onClick={() => clickColumn(row, column.id)}
                              >
                                {done ? "✓" : "·"}
                              </button>
                            </td>
                          );
                        })}
                      </tr>
                    ))}
                  </tbody>
                  <tfoot>
                    <tr>
                      <th scope="row" className="board-name">
                        {t("board.total")}
                      </th>
                      {data.lessonDates.map((date) => {
                        const summary = summarizeLesson(rows, date);
                        return (
                          <td key={date} className="board-cell small">
                            {isFutureDate(date, data.today) ? "" : `✓${summary.present} ⏱${summary.late} ✗${summary.absent}`}
                          </td>
                        );
                      })}
                      {showMonthPaid && (
                        <td className="board-cell small">
                          {rows.filter((row) => row.isPaid).length}/{rows.length}
                        </td>
                      )}
                      {data.columns.map((column) => (
                        <td key={column.id} className="board-cell small">
                          {rows.filter((row) => row.doneColumnIds.includes(column.id)).length}/{rows.length}
                        </td>
                      ))}
                    </tr>
                  </tfoot>
                </table>
              </div>
            </>
          )}

          {data && data.guests.length > 0 && (
            <div className="board-guests">
              <h3>{t("makeUp.guestsTitle")}</h3>
              <ul className="column-list">
                {data.guests.map((guest) => (
                  <li key={`${guest.studentId}-${guest.date}`}>
                    <span>
                      <strong>{guest.fullName}</strong>
                      <span className="muted small">
                        {t("makeUp.guestLine", {
                          group: guest.groupName,
                          date: formatLessonDate(guest.date, "long"),
                          forDate: formatLessonDate(guest.forDate, "long"),
                        })}
                      </span>
                    </span>
                    {data.canMarkAttendance && (
                      <Button variant="ghost" onClick={() => removeGuest(guest.studentId, guest.date)} aria-label={`${t("makeUp.remove")} ${guest.fullName}`}>
                        {t("makeUp.remove")}
                      </Button>
                    )}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </section>
      )}

      {showScan && groupId !== null && (
        <ScanDialog
          groupId={groupId}
          onClose={() => {
            setShowScan(false);
            board.reload();
          }}
        />
      )}

      {showMakeUp && groupId !== null && data && (
        <MakeUpDialog
          groupId={groupId}
          lessonDates={data.lessonDates.filter((date) => !isFutureDate(date, data.today))}
          today={data.today}
          onClose={() => setShowMakeUp(false)}
          onAdded={() => {
            setShowMakeUp(false);
            setToast(t("makeUp.added"));
            board.reload();
          }}
        />
      )}

      {closingDate !== null && (
        <ConfirmDialog
          title={t("board.closeTitle")}
          body={t("board.closeBody", { date: formatLessonDate(closingDate, "long") })}
          confirmLabel={t("board.closeLesson")}
          busy={closeBusy}
          onConfirm={confirmCloseLesson}
          onCancel={() => setClosingDate(null)}
        />
      )}

      {showColumns && (
        <ColumnsDialog
          onClose={() => setShowColumns(false)}
          onChanged={() => {
            setFilterValue("");
            board.reload();
          }}
        />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

// Add, archive and restore the custom columns ("paid booklet unit 3", ...).
function ColumnsDialog({ onClose, onChanged }: { onClose: () => void; onChanged: () => void }) {
  const { t, errorMessage } = useI18n();
  const loadColumns = useCallback(() => api.listTrackingColumns(true), []);
  const columns = useLoad<TrackingColumn[]>(loadColumns);

  const [name, setName] = useState("");
  const [gradeLevel, setGradeLevel] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function run(action: () => Promise<unknown>) {
    setBusy(true);
    setError(null);
    try {
      await action();
      columns.reload();
      onChanged();
    } catch (actionError) {
      setError(errorMessage(actionError));
    } finally {
      setBusy(false);
    }
  }

  async function handleAdd(event: FormEvent) {
    event.preventDefault();
    await run(async () => {
      await api.createTrackingColumn({ name: name.trim(), gradeLevel });
      setName("");
    });
  }

  return (
    <Dialog title={t("board.columns")} onClose={onClose} footer={<Button onClick={onClose}>{t("common.close")}</Button>}>
      <p className="muted small">{t("board.columnsHelp")}</p>
      {error && <Alert>{error}</Alert>}

      <form onSubmit={handleAdd} noValidate>
        <Field label={t("board.columnName")} value={name} onChange={(event) => setName(event.target.value)} maxLength={100} placeholder={t("board.columnExample")} />
        <SelectField
          label={t("groups.grade")}
          value={gradeLevel ?? ""}
          onChange={(event) => setGradeLevel(event.target.value === "" ? null : Number(event.target.value))}
        >
          <option value="">{t("students.allGrades")}</option>
          {GRADE_LEVELS.map((grade) => (
            <option key={grade} value={grade}>
              {t(`grade.${grade}` as TranslationKey)}
            </option>
          ))}
        </SelectField>
        <Button type="submit" busy={busy} disabled={name.trim().length < 2}>
          {t("board.addColumn")}
        </Button>
      </form>

      {columns.data === null && columns.error === null && <SkeletonRows rows={2} />}
      {columns.data !== null && columns.data.length > 0 && (
        <ul className="column-list">
          {columns.data.map((column) => (
            <li key={column.id} className={column.isArchived ? "muted" : undefined}>
              <span>
                <strong>{column.name}</strong>
                <span className="muted small">
                  {" · "}
                  {column.gradeLevel === null ? t("students.allGrades") : t(`grade.${column.gradeLevel}` as TranslationKey)}
                  {" · "}
                  {t("board.doneCount", { count: String(column.doneCount) })}
                  {column.isArchived && ` · ${t("board.archived")}`}
                </span>
              </span>
              <Button
                variant="ghost"
                disabled={busy}
                onClick={() => run(() => api.setTrackingColumnArchived(column.id, !column.isArchived))}
                aria-label={`${column.isArchived ? t("common.restore") : t("board.archive")} ${column.name}`}
              >
                {column.isArchived ? t("common.restore") : t("board.archive")}
              </Button>
            </li>
          ))}
        </ul>
      )}
    </Dialog>
  );
}
