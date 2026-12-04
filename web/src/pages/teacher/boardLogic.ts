// The small rules of the monthly board, kept apart from the page so they are unit tested.

import type { AttendanceStatus, BoardRow } from "../../api/types";

// One click moves a cell along: empty → present → late → absent → empty.
export function nextAttendance(current: AttendanceStatus | null): AttendanceStatus | null {
  switch (current) {
    case null:
      return "Present";
    case "Present":
      return "Late";
    case "Late":
      return "Absent";
    case "Absent":
      return null;
    case "MadeUp":
      // A made-up absence changes only through the make-up itself.
      return "MadeUp";
  }
}

export function attendanceOn(row: BoardRow, date: string): AttendanceStatus | null {
  return row.attendance.find((cell) => cell.date === date)?.status ?? null;
}

// A copy of the row with one cell changed (the page shows the change before the server answers).
export function withAttendance(row: BoardRow, date: string, status: AttendanceStatus | null): BoardRow {
  const others = row.attendance.filter((cell) => cell.date !== date);
  return { ...row, attendance: status === null ? others : [...others, { date, status }] };
}

export function withPaid(row: BoardRow, isPaid: boolean): BoardRow {
  return { ...row, isPaid };
}

// Teachers paid per lesson: tick or untick one lesson.
export function withLessonPaid(row: BoardRow, date: string, isPaid: boolean): BoardRow {
  const others = row.paidLessonDates.filter((d) => d !== date);
  return { ...row, paidLessonDates: isPaid ? [...others, date] : others };
}

export function withColumnDone(row: BoardRow, columnId: number, isDone: boolean): BoardRow {
  const others = row.doneColumnIds.filter((id) => id !== columnId);
  return { ...row, doneColumnIds: isDone ? [...others, columnId] : others };
}

export interface LessonSummary {
  present: number;
  late: number;
  absent: number;
  empty: number;
}

// Counts for the footer of one lesson column.
export function summarizeLesson(rows: BoardRow[], date: string): LessonSummary {
  const summary: LessonSummary = { present: 0, late: 0, absent: 0, empty: 0 };
  for (const row of rows) {
    const status = attendanceOn(row, date);
    if (status === "Present") summary.present++;
    else if (status === "Late") summary.late++;
    else if (status === "Absent") summary.absent++;
    else summary.empty++;
  }
  return summary;
}

// "2026-11" ↔ { year, month }. The month picker of the browser uses this format.
export function toMonthValue(year: number, month: number): string {
  return `${year}-${String(month).padStart(2, "0")}`;
}

export function parseMonthValue(value: string): { year: number; month: number } | null {
  const match = /^(\d{4})-(\d{2})$/.exec(value);
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]);
  return month >= 1 && month <= 12 ? { year, month } : null;
}

export function shiftMonth(year: number, month: number, by: number): { year: number; month: number } {
  const index = year * 12 + (month - 1) + by;
  return { year: Math.floor(index / 12), month: (index % 12) + 1 };
}

// Dates are "yyyy-mm-dd" text, so comparing the text compares the dates.
export function isFutureDate(date: string, today: string): boolean {
  return date > today;
}
