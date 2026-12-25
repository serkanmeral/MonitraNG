<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import FullCalendar from '@fullcalendar/vue3';
import dayGridPlugin from '@fullcalendar/daygrid';
import timeGridPlugin from '@fullcalendar/timegrid';
import interactionPlugin from '@fullcalendar/interaction';
import trLocale from '@fullcalendar/core/locales/tr';
import type { CalendarOptions, DateSelectArg, DatesSetArg, EventClickArg, EventInput } from '@fullcalendar/core';
import PmMeetingDocField from '@/components/apps/project-management/PmMeetingDocField.vue';
import PmPickDocumentDialog from '@/components/apps/project-management/PmPickDocumentDialog.vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { useKeeperDirectoryPicker } from '@/composables/useKeeperDirectoryPicker';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import { usePmDate } from '@/composables/usePmDate';
import { usePanelErrorNotify } from '@/composables/useApiErrorNotify';
import { useAppToast } from '@/composables/useAppToast';
import { useLocaleStore } from '@/stores/locale';
import {
  diCreateFileResource,
  diCreateMarkdown,
  diGetById,
  diGetMarkdownContent,
  diGetTemplateCategoryTree,
  diListTemplates,
  diUpdateMarkdown,
} from '@/services/documentIntelligenceService';
import {
  pmCreateMeeting,
  pmCreateMeetingAction,
  pmCreateMeetingAttendance,
  pmCreateMeetingPerson,
  pmCreateMeetingSeries,
  pmDateInput,
  pmDatePayload,
  pmDateTimeInput,
  pmDateTimePayload,
  pmDeleteMeeting,
  pmDeleteMeetingAction,
  pmDeleteMeetingAttendance,
  pmDeleteMeetingSeries,
  pmGetMeeting,
  pmGetProjectMeetings,
  pmListProjectMeetingPeople,
  pmUpdateMeeting,
  pmUpdateMeetingAction,
  pmUpdateMeetingAttendance,
  pmUpdateMeetingSeries,
} from '@/services/projectManagementService';
import type { DiResource, DiTemplateSummary, DiTreeNode } from '@/types/apps/documentIntelligence';
import type {
  PmAttendancePresence,
  PmMeeting,
  PmMeetingAction,
  PmMeetingAttendance,
  PmMeetingPerson,
  PmMeetingActionStatus,
  PmMeetingActionTarget,
  PmMeetingSeries,
  PmMeetingStatus,
  PmWbsItem,
} from '@/types/apps/projectManagement';
import { diPageResourceLabel } from '@/utils/diPageResource';
import {
  ensureProjectMeetingsFolder,
  PM_LIBRARY_MEETINGS_FOLDER,
  resolvePmLibraryAutoTags,
} from '@/utils/pmProjectLibrary';
import { fileTitle, minutesReaderFor, parseMinutesDocx, type ParsedMinutes } from '@/utils/pmMinutesDocx';
import { FileTextIcon, PlusIcon, TrashIcon } from 'vue-tabler-icons';

type DocSource = 'write' | 'existing';
type MeetingSurface = 'calendar' | 'list' | 'minutes';
type MeetingDocKind = 'agenda' | 'minutes';
type MeetingDialogTab = 'event' | 'people' | 'agenda' | 'minutes' | 'actions';
type MeetingDoc = {
  source: DocSource;
  resourceId: string;
  resourceName: string;
  body: string;
  canSync: boolean;
  version: number;
  loading: boolean;
};

const props = defineProps<{
  projectId: string;
  projectCode: string;
  hubFolderId?: string | null;
  wbs: PmWbsItem[];
  loading?: boolean;
  meetingFocus?: { id: string; n: number; tab?: MeetingDialogTab } | null;
}>();

const emit = defineEmits<{
  changed: [];
  hubReady: [id: string];
  navigate: [tab: string];
  closed: [];
}>();

const { t, locale } = useAppI18n();
const localeStore = useLocaleStore();
const { formatPmDateOrDash, formatPmDateTime } = usePmDate();
const panelError = usePanelErrorNotify('errors.dg.generic');
const toast = useAppToast();

const calendarPlugins = [dayGridPlugin, timeGridPlugin, interactionPlugin];
const isEnglishUi = computed(() => {
  const code = (localeStore.locale || locale() || 'tr').toLowerCase();
  return code.startsWith('en');
});

const surface = ref<MeetingSurface>('calendar');
const pickTarget = ref<MeetingDocKind>('minutes');
const meetingTab = ref<MeetingDialogTab>('event');
const agendaDoc = ref<MeetingDoc>(emptyMeetingDoc());
const minutesDoc = ref<MeetingDoc>(emptyMeetingDoc());

const meetingDialog = ref(false);
const minutesImportOpen = ref(false);
const minutesImportFile = ref<File | null>(null);
const minutesImportTemplateId = ref<string | null>(null);
const minutesImportTemplates = ref<DiTemplateSummary[]>([]);
const minutesImportCategoryPath = ref<Record<string, string>>({});
const minutesImportTemplatesLoading = ref(false);
const minutesImportPreview = ref<ParsedMinutes | null>(null);
const minutesImportBusy = ref(false);
const seriesDialog = ref(false);
const actionDialog = ref(false);
const pickOpen = ref(false);
const saving = ref(false);
const deleting = ref(false);
const statusBusyId = ref<string | null>(null);
const closingId = ref<string | null>(null);
const editingMeetingId = ref<string | null>(null);
const editingSeriesId = ref<string | null>(null);
const editingActionId = ref<string | null>(null);
const actionMeetingId = ref<string | null>(null);
const deleteMeetingTarget = ref<PmMeeting | null>(null);
const deleteSeriesTarget = ref<PmMeetingSeries | null>(null);
const deleteActionTarget = ref<PmMeetingAction | null>(null);
const cancelTarget = ref<PmMeeting | null>(null);
const cancelReasonDraft = ref('');

const meetingForm = ref(emptyMeetingForm());
const pendingInternalIds = ref<string[]>([]);
const pendingExternalIds = ref<string[]>([]);
const projectPeople = ref<PmMeetingPerson[]>([]);
const draftAttendance = ref<PmMeetingAttendance[]>([]);
const attendanceBaseline = ref<PmMeetingAttendance[]>([]);
const draftActions = ref<PmMeetingAction[]>([]);
const internalPicker = useKeeperDirectoryPicker('user');
const actionUserPicker = useKeeperDirectoryPicker('user');
const attendancePresenceValues = ['invited', 'confirmed', 'attended', 'absent', 'excused'] as const;
const seriesForm = ref(emptySeriesForm());
const actionForm = ref(emptyActionForm());
const loadedMeeting = ref<PmMeeting | null>(null);
const seriesRows = ref<PmMeetingSeries[]>([]);
const calendarItems = ref<PmMeeting[]>([]);
const adhocItems = ref<PmMeeting[]>([]);
const occurrenceItems = ref<PmMeeting[]>([]);
const openCount = ref(0);
const overdueCount = ref(0);
const summaryLoading = ref(false);
const calendarLoading = ref(false);
const adhocLoading = ref(false);
const occurrenceLoading = ref(false);
const calendarRange = ref<{ from: string; to: string } | null>(null);
const adhocSearch = ref('');
const adhocFrom = ref(defaultAdhocFrom());
const adhocTo = ref('');
const adhocPage = ref(1);
const adhocItemsPerPage = ref(25);
const adhocTotal = ref(0);
const occurrencePage = ref(1);
const occurrenceItemsPerPage = ref(25);
const occurrenceTotal = ref(0);
const occurrenceSeries = ref<PmMeetingSeries | null>(null);
const occurrenceDialog = ref(false);
const minutesItems = ref<PmMeeting[]>([]);
const minutesLoading = ref(false);
const minutesSearch = ref('');
const minutesFrom = ref(defaultAdhocFrom());
const minutesTo = ref('');
const minutesPage = ref(1);
const minutesItemsPerPage = ref(25);
const minutesTotal = ref(0);
const minutesPile = ref<'present' | 'missing'>('present');
const minutesSeriesId = ref('');
const pageSizeOptions = [
  { value: 10, title: '10' },
  { value: 25, title: '25' },
  { value: 50, title: '50' },
  { value: 100, title: '100' },
];

const EVENT_STATUS_META: Record<PmMeetingStatus, { icon: string; color: string }> = {
  scheduled: { icon: 'mdi-calendar-clock', color: 'info' },
  held: { icon: 'mdi-check-circle-outline', color: 'success' },
  cancelled: { icon: 'mdi-calendar-remove', color: 'error' },
};

function themeColor(name: string) {
  return `rgb(var(--v-theme-${name}))`;
}

function emptyMeetingForm() {
  return {
    name: '',
    startAt: '',
    endAt: '',
    wbsId: '',
    location: '',
    meetingUrl: '',
    attendees: '',
    note: '',
    status: 'scheduled' as PmMeetingStatus,
    cancelReason: '',
  };
}

function emptyMeetingDoc(body = ''): MeetingDoc {
  return {
    source: 'write',
    resourceId: '',
    resourceName: '',
    body,
    canSync: false,
    version: 0,
    loading: false,
  };
}

function emptySeriesForm() {
  return {
    name: '',
    wbsId: '',
    weekday: 1,
    startTime: '09:00',
    durationMinutes: 60,
    firstStart: '',
    until: '',
    location: '',
    meetingUrl: '',
    agenda: '',
    attendees: '',
    note: '',
  };
}

function emptyActionForm() {
  return {
    title: '',
    code: '',
    userIds: [] as string[],
    personIds: [] as string[],
    organizations: [] as string[],
    dueDate: '',
    status: 'open' as PmMeetingActionStatus,
    wbsId: '',
    note: '',
  };
}

function defaultAdhocFrom() {
  const date = new Date();
  date.setDate(date.getDate() - 30);
  return pmDateInput(date.toISOString());
}

const actionStatusItems = computed(() => [
  { title: t('projectManagement.meeting.status.open'), value: 'open' },
  { title: t('projectManagement.meeting.status.inProgress'), value: 'inProgress' },
  { title: t('projectManagement.meeting.status.done'), value: 'done' },
  { title: t('projectManagement.meeting.status.waived'), value: 'waived' },
]);

const eventStatusChoices = computed(() =>
  (['scheduled', 'held', 'cancelled'] as PmMeetingStatus[]).map((value) => ({
    value,
    title: t(`projectManagement.meeting.eventStatus.${value}`),
    icon: EVENT_STATUS_META[value].icon,
    color: EVENT_STATUS_META[value].color,
  })),
);

const weekdayItems = computed(() =>
  [1, 2, 3, 4, 5, 6, 7].map((value) => ({
    value,
    title: t(`projectManagement.meeting.weekdayName.${value}`),
  })),
);

const wbsItems = computed(() => [
  { title: t('projectManagement.meeting.projectLevel'), value: '' },
  ...props.wbs.map((row) => ({
    title: `${row.wbsCode || '—'} ${row.name}`,
    value: row.id,
  })),
]);

const seriesHeaders = computed(() => [
  { title: t('projectManagement.fields.name'), key: 'name', minWidth: 220 },
  { title: t('projectManagement.meeting.weekday'), key: 'weekday', width: 140 },
  { title: t('projectManagement.meeting.startTime'), key: 'startTime', width: 120 },
  { title: t('projectManagement.meeting.seriesUntil'), key: 'until', width: 130 },
  { title: t('projectManagement.meeting.occurrences'), key: 'occurrenceCount', width: 110 },
  { title: t('projectManagement.meeting.open'), key: 'openActionCount', width: 130 },
  { title: t('projectManagement.actions'), key: 'actions', width: 160, sortable: false, align: 'end' as const },
]);

const adhocHeaders = computed(() => [
  { title: t('projectManagement.meeting.startAt'), key: 'startAt', width: 180 },
  { title: t('projectManagement.fields.name'), key: 'name', minWidth: 220 },
  { title: t('projectManagement.fields.status'), key: 'status', width: 130 },
  { title: t('projectManagement.meeting.agenda'), key: 'agenda', width: 110, sortable: false },
  { title: t('projectManagement.meeting.minutes'), key: 'minutes', width: 110, sortable: false },
  { title: t('projectManagement.meeting.open'), key: 'openActionCount', width: 130 },
  { title: t('projectManagement.actions'), key: 'actions', width: 140, sortable: false, align: 'end' as const },
]);

const occurrenceHeaders = computed(() => [
  { title: t('projectManagement.meeting.startAt'), key: 'startAt', width: 180 },
  { title: t('projectManagement.fields.status'), key: 'status', width: 130 },
  { title: t('projectManagement.meeting.agenda'), key: 'agenda', width: 110, sortable: false },
  { title: t('projectManagement.meeting.minutes'), key: 'minutes', width: 110, sortable: false },
  { title: t('projectManagement.meeting.open'), key: 'openActionCount', width: 130 },
  { title: t('projectManagement.actions'), key: 'actions', width: 140, sortable: false, align: 'end' as const },
]);

const minutesHeaders = computed(() => [
  { title: t('projectManagement.meeting.startAt'), key: 'startAt', width: 180 },
  { title: t('projectManagement.fields.name'), key: 'name', minWidth: 220 },
  { title: t('projectManagement.meeting.fromSeries'), key: 'series', width: 160 },
  { title: t('projectManagement.fields.status'), key: 'status', width: 130 },
  { title: t('projectManagement.meeting.minutes'), key: 'minutes', width: 130, sortable: false },
  { title: t('projectManagement.meeting.open'), key: 'openActionCount', width: 130 },
  { title: t('projectManagement.actions'), key: 'actions', width: 160, sortable: false, align: 'end' as const },
]);

const minutesSeriesItems = computed(() => [
  { title: t('projectManagement.meeting.allSeries'), value: '' },
  ...seriesRows.value.map((row) => ({ title: row.name, value: row.id })),
]);

function findMeeting(id?: string | null): PmMeeting | null {
  if (!id) return null;
  const listed = (
    calendarItems.value.find((row) => row.id === id) ||
    adhocItems.value.find((row) => row.id === id) ||
    occurrenceItems.value.find((row) => row.id === id) ||
    minutesItems.value.find((row) => row.id === id) ||
    null
  );
  if (meetingDialog.value && loadedMeeting.value?.id === id) return loadedMeeting.value;
  return listed || (loadedMeeting.value?.id === id ? loadedMeeting.value : null);
}

function rememberAttendance(meetingId: string, rows: PmMeetingAttendance[]) {
  const apply = (list: PmMeeting[]) => list.map((row) => (
    row.id === meetingId ? { ...row, attendance: rows } : row
  ));
  calendarItems.value = apply(calendarItems.value);
  adhocItems.value = apply(adhocItems.value);
  occurrenceItems.value = apply(occurrenceItems.value);
  minutesItems.value = apply(minutesItems.value);
  if (loadedMeeting.value?.id === meetingId) {
    loadedMeeting.value = { ...loadedMeeting.value, attendance: rows };
  }
}

const editingMeeting = computed(() => findMeeting(editingMeetingId.value));
const sessionActions = ref<PmMeetingAction[]>([]);
const visibleActions = computed(() => (editingMeetingId.value ? sessionActions.value : draftActions.value));
const firmOptions = computed(() => {
  const names = new Map<string, string>();
  const remember = (value: string | null | undefined) => {
    const name = (value || '').trim();
    if (!name) return;
    const key = name.toLocaleLowerCase('tr');
    if (!names.has(key)) names.set(key, name);
  };
  for (const person of projectPeople.value) remember(person.organization);
  for (const firm of actionForm.value.organizations || []) remember(firm);
  return [...names.values()].sort((a, b) => a.localeCompare(b, 'tr'));
});
const externalTargetItems = computed(() =>
  [...projectPeople.value].sort((a, b) => a.name.localeCompare(b.name, 'tr')),
);
const isSeriesOccurrence = computed(() => Boolean(editingMeeting.value?.seriesId) && !editingMeeting.value?.detached);

const derivedWeekday = computed(() => isoWeekdayFromInput(seriesForm.value.firstStart) || seriesForm.value.weekday);

const canSaveMeeting = computed(() => Boolean(meetingForm.value.name.trim() && meetingForm.value.startAt));
const canSaveSeries = computed(() => {
  if (!seriesForm.value.name.trim()) return false;
  if (editingSeriesId.value) return Boolean(seriesForm.value.until && seriesForm.value.startTime);
  return Boolean(seriesForm.value.firstStart && seriesForm.value.until);
});
const canSaveAction = computed(() => {
  if (!actionForm.value.title.trim()) return false;
  if (actionForm.value.status === 'waived' && !actionForm.value.note.trim()) return false;
  return true;
});

const calendarEvents = computed<EventInput[]>(() =>
  calendarItems.value
    .map((row) => toCalendarEvent(row))
    .filter((row): row is EventInput => Boolean(row)),
);

const calendarOptions = computed<CalendarOptions>(() => ({
  plugins: calendarPlugins,
  locale: isEnglishUi.value ? 'en' : trLocale,
  initialView: 'timeGridWeek',
  headerToolbar: {
    left: 'prev,next today',
    center: 'title',
    right: 'dayGridMonth,timeGridWeek,timeGridDay',
  },
  firstDay: 1,
  height: 680,
  nowIndicator: true,
  selectable: true,
  selectMirror: true,
  editable: false,
  allDaySlot: false,
  slotMinTime: '07:00:00',
  slotMaxTime: '20:00:00',
  scrollTime: '08:00:00',
  dayMaxEvents: true,
  events: calendarEvents.value,
  datesSet: handleDatesSet,
  select: handleDateSelect,
  eventClick: handleEventClick,
}));

function meetingStart(row: PmMeeting): string | null {
  return row.startAt || row.heldAt || null;
}

function meetingEnd(row: PmMeeting): string | null {
  if (row.endAt) return row.endAt;
  const start = meetingStart(row);
  if (!start) return null;
  const date = new Date(start);
  if (Number.isNaN(date.getTime())) return null;
  date.setMinutes(date.getMinutes() + 60);
  return date.toISOString();
}

function meetingStatus(row: PmMeeting): PmMeetingStatus {
  const raw = String(row.status || '').toLowerCase();
  if (raw === 'held' || raw === 'cancelled' || raw === 'scheduled') return raw;
  return 'scheduled';
}

function toCalendarEvent(row: PmMeeting): EventInput | null {
  const start = meetingStart(row);
  if (!start) return null;
  const status = meetingStatus(row);
  const meta = EVENT_STATUS_META[status];
  const classes = ['pm-cal-event', `pm-cal-${status}`];
  if (row.seriesId && !row.detached) classes.push('pm-cal-series');
  if (row.detached) classes.push('pm-cal-detached');
  return {
    id: row.id,
    title: row.name,
    start,
    end: meetingEnd(row) || undefined,
    backgroundColor: themeColor(meta.color),
    borderColor: themeColor(meta.color),
    textColor: themeColor(`on-${meta.color}`),
    classNames: classes,
  };
}

function isoWeekdayFromInput(value?: string | null): number {
  if (!value) return 0;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return 0;
  const day = date.getDay();
  return day === 0 ? 7 : day;
}

function padTime(date: Date): string {
  const hours = String(date.getHours()).padStart(2, '0');
  const minutes = String(date.getMinutes()).padStart(2, '0');
  return `${hours}:${minutes}`;
}

function nextHourRange(): { start: Date; end: Date } {
  const start = new Date();
  start.setMinutes(0, 0, 0);
  start.setHours(start.getHours() + 1);
  const end = new Date(start);
  end.setHours(end.getHours() + 1);
  return { start, end };
}

function defaultUntil(from: Date): string {
  const until = new Date(from);
  until.setDate(until.getDate() + 12 * 7);
  return pmDateInput(until.toISOString());
}

function durationMinutes(start: string, end: string): number {
  const from = new Date(start);
  const to = new Date(end);
  if (Number.isNaN(from.getTime()) || Number.isNaN(to.getTime())) return 60;
  const mins = Math.round((to.getTime() - from.getTime()) / 60000);
  if (mins < 15) return 15;
  if (mins > 480) return 480;
  return mins;
}

function timesChanged(row: PmMeeting): boolean {
  const nextStart = pmDateTimePayload(meetingForm.value.startAt);
  const nextEnd = pmDateTimePayload(meetingForm.value.endAt);
  const prevStart = meetingStart(row);
  const prevEnd = meetingEnd(row);
  const startDiff = nextStart && prevStart ? new Date(nextStart).getTime() !== new Date(prevStart).getTime() : Boolean(nextStart) !== Boolean(prevStart);
  const endDiff = nextEnd && prevEnd ? new Date(nextEnd).getTime() !== new Date(prevEnd).getTime() : Boolean(nextEnd) !== Boolean(prevEnd);
  return startDiff || endDiff;
}

function wbsName(id?: string | null) {
  if (!id) return t('projectManagement.meeting.projectLevel');
  const row = props.wbs.find((item) => item.id === id);
  if (!row) return id;
  return `${row.wbsCode || '—'} ${row.name}`;
}

function seriesName(id?: string | null) {
  if (!id) return '';
  return seriesRows.value.find((row) => row.id === id)?.name || t('projectManagement.meeting.fromSeries');
}

function weekdayLabel(value: number) {
  return t(`projectManagement.meeting.weekdayName.${value}`);
}

function eventStatusLabel(status?: string | null) {
  const key = `projectManagement.meeting.eventStatus.${status || 'scheduled'}`;
  const label = t(key);
  return label === key ? status || 'scheduled' : label;
}

function eventStatusColor(status?: string | null) {
  const key = (status || 'scheduled') as PmMeetingStatus;
  return EVENT_STATUS_META[key]?.color || 'primary';
}

function actionStatusLabel(status?: string | null) {
  const key = `projectManagement.meeting.status.${status || 'open'}`;
  const label = t(key);
  return label === key ? status || 'open' : label;
}

function actionStatusColor(row: PmMeetingAction) {
  if (row.status === 'waived') return 'warning';
  if (row.status === 'done') return 'success';
  if (row.overdue) return 'error';
  return 'info';
}

function resourceHref(id: string) {
  return `/apps/document-intelligence/r/${encodeURIComponent(id)}`;
}

async function resolveDocumentLabel(id: string) {
  if (!id) return '';
  try {
    const resource = await diGetById(id);
    return diPageResourceLabel(resource) || id;
  } catch {
    return id;
  }
}

async function loadSummary() {
  if (!props.projectId) return;
  summaryLoading.value = true;
  try {
    const pack = await pmGetProjectMeetings(props.projectId, {
      kind: 'all',
      skip: 0,
      take: 0,
      includeSeries: true,
    });
    seriesRows.value = pack.series ?? [];
    openCount.value = pack.openActionCount ?? 0;
    overdueCount.value = pack.overdueActionCount ?? 0;
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
  } finally {
    summaryLoading.value = false;
  }
}

async function loadCalendar() {
  if (!props.projectId || !calendarRange.value) return;
  calendarLoading.value = true;
  try {
    const pack = await pmGetProjectMeetings(props.projectId, {
      kind: 'all',
      from: calendarRange.value.from,
      to: calendarRange.value.to,
      skip: 0,
      take: 200,
      includeSeries: false,
    });
    calendarItems.value = pack.items ?? [];
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
  } finally {
    calendarLoading.value = false;
  }
}

async function loadAdhoc() {
  if (!props.projectId) return;
  adhocLoading.value = true;
  try {
    const skip = (adhocPage.value - 1) * adhocItemsPerPage.value;
    const pack = await pmGetProjectMeetings(props.projectId, {
      kind: 'adhoc',
      from: adhocFrom.value || undefined,
      to: adhocTo.value || undefined,
      q: adhocSearch.value.trim() || undefined,
      skip,
      take: adhocItemsPerPage.value,
      includeSeries: false,
    });
    adhocItems.value = pack.items ?? [];
    adhocTotal.value = pack.total ?? 0;
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
  } finally {
    adhocLoading.value = false;
  }
}

async function loadOccurrences() {
  const series = occurrenceSeries.value;
  if (!props.projectId || !series) return;
  occurrenceLoading.value = true;
  try {
    const skip = (occurrencePage.value - 1) * occurrenceItemsPerPage.value;
    const pack = await pmGetProjectMeetings(props.projectId, {
      seriesId: series.id,
      skip,
      take: occurrenceItemsPerPage.value,
      includeSeries: false,
    });
    occurrenceItems.value = pack.items ?? [];
    occurrenceTotal.value = pack.total ?? 0;
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
  } finally {
    occurrenceLoading.value = false;
  }
}

async function loadMinutes() {
  if (!props.projectId) return;
  minutesLoading.value = true;
  try {
    const skip = (minutesPage.value - 1) * minutesItemsPerPage.value;
    const pack = await pmGetProjectMeetings(props.projectId, {
      kind: 'all',
      from: minutesFrom.value || undefined,
      to: minutesTo.value || undefined,
      q: minutesSearch.value.trim() || undefined,
      seriesId: minutesSeriesId.value || undefined,
      minutes: minutesPile.value,
      skip,
      take: minutesItemsPerPage.value,
      includeSeries: false,
    });
    minutesItems.value = pack.items ?? [];
    minutesTotal.value = pack.total ?? 0;
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
  } finally {
    minutesLoading.value = false;
  }
}

async function reloadViews() {
  await Promise.all([
    loadSummary(),
    calendarRange.value ? loadCalendar() : Promise.resolve(),
    surface.value === 'list' ? loadAdhoc() : Promise.resolve(),
    surface.value === 'minutes' ? loadMinutes() : Promise.resolve(),
    occurrenceDialog.value && occurrenceSeries.value ? loadOccurrences() : Promise.resolve(),
  ]);
}

function patchMeetingActions(meetingId: string, actions: PmMeetingAction[]) {
  const openActionCount = actions.filter((row) => row.open).length;
  const apply = (row: PmMeeting): PmMeeting => (
    row.id === meetingId
      ? { ...row, actions, actionCount: actions.length, openActionCount }
      : row
  );
  if (loadedMeeting.value?.id === meetingId) loadedMeeting.value = apply(loadedMeeting.value);
  calendarItems.value = calendarItems.value.map(apply);
  adhocItems.value = adhocItems.value.map(apply);
  occurrenceItems.value = occurrenceItems.value.map(apply);
  minutesItems.value = minutesItems.value.map(apply);
}

function showSessionActions(actions: PmMeetingAction[]) {
  sessionActions.value = actions;
  const id = editingMeetingId.value;
  if (id) patchMeetingActions(id, actions);
}

function upsertSessionAction(action: PmMeetingAction) {
  const index = sessionActions.value.findIndex((row) => row.id === action.id);
  const next = sessionActions.value.slice();
  if (index >= 0) next[index] = action;
  else next.unshift(action);
  showSessionActions(next);
}

function removeSessionAction(id: string) {
  showSessionActions(sessionActions.value.filter((row) => row.id !== id));
}

async function refreshOpenMeetingActions() {
  const id = editingMeetingId.value;
  if (!meetingDialog.value || !id) return;
  const meeting = await pmGetMeeting(id);
  if (!meetingDialog.value || editingMeetingId.value !== id) return;
  const server = meeting.actions ?? [];
  const merged = server.slice();
  for (const row of sessionActions.value) {
    if (!merged.some((item) => item.id === row.id)) merged.unshift(row);
  }
  showSessionActions(merged);
}

function notifyChanged() {
  emit('changed');
  void reloadViews();
  void refreshOpenMeetingActions().catch((error) => {
    panelError(error, 'projectManagement.errors.loadFailed');
  });
}

function handleDatesSet(info: DatesSetArg) {
  const from = info.start.toISOString();
  const to = info.end.toISOString();
  if (calendarRange.value?.from === from && calendarRange.value?.to === to) return;
  calendarRange.value = { from, to };
  void loadCalendar();
}

function handleDateSelect(info: DateSelectArg) {
  info.view.calendar.unselect();
  openCreateMeeting(info.start, info.end);
}

function handleEventClick(info: EventClickArg) {
  info.jsEvent.preventDefault();
  const row = findMeeting(info.event.id);
  if (row) void openEditMeeting(row);
}

function openOccurrenceDialog(row: PmMeetingSeries) {
  occurrenceSeries.value = row;
  occurrenceDialog.value = true;
  if (occurrencePage.value !== 1) occurrencePage.value = 1;
  else void loadOccurrences();
}

function onSeriesRow(_event: Event, row: { item: PmMeetingSeries }) {
  openOccurrenceDialog(row.item);
}

function onAdhocRow(_event: Event, row: { item: PmMeeting }) {
  void openEditMeeting(row.item);
}

function onOccurrenceRow(_event: Event, row: { item: PmMeeting }) {
  void openEditMeeting(row.item);
}

function onMinutesRow(_event: Event, row: { item: PmMeeting }) {
  void openEditMeeting(row.item, 'minutes');
}

function startWriteMinutes() {
  minutesPile.value = 'missing';
  if (surface.value !== 'minutes') surface.value = 'minutes';
  else if (minutesPage.value !== 1) minutesPage.value = 1;
  else void loadMinutes();
}

function openCreateMeeting(start?: Date, end?: Date) {
  editingMeetingId.value = null;
  meetingTab.value = 'event';
  const range = start && end ? { start, end } : nextHourRange();
  const form = emptyMeetingForm();
  form.startAt = pmDateTimeInput(range.start.toISOString());
  form.endAt = pmDateTimeInput(range.end.toISOString());
  meetingForm.value = form;
  agendaDoc.value = emptyMeetingDoc();
  minutesDoc.value = emptyMeetingDoc();
  draftActions.value = [];
  void seedAttendance([]);
  void loadProjectPeople();
  meetingDialog.value = true;
}

const minutesImportItems = computed(() =>
  minutesImportTemplates.value.map((row) => ({
    title: row.name,
    value: row.id,
    subtitle: minutesImportCategoryPath.value[row.categoryId || ''] || row.code || '',
  })),
);

const selectedMinutesTemplate = computed(() =>
  minutesImportTemplates.value.find((row) => row.id === minutesImportTemplateId.value) || null,
);

function resetMinutesImport() {
  minutesImportFile.value = null;
  minutesImportTemplateId.value = null;
  minutesImportPreview.value = null;
}

async function openMinutesImport() {
  resetMinutesImport();
  minutesImportOpen.value = true;
  const prefer = () => {
    const preferred = minutesImportTemplates.value.find((row) => minutesReaderFor(row.code));
    if (preferred) minutesImportTemplateId.value = preferred.id;
  };
  if (minutesImportTemplates.value.length) {
    prefer();
    return;
  }
  minutesImportTemplatesLoading.value = true;
  try {
    const [listed, tree] = await Promise.all([
      diListTemplates(),
      diGetTemplateCategoryTree(),
    ]);
    const paths: Record<string, string> = {};
    const walk = (nodes: DiTreeNode[], prefix: string) => {
      for (const node of nodes || []) {
        const path = prefix ? `${prefix} / ${node.name}` : node.name;
        paths[node.id] = path;
        walk(node.children || [], path);
      }
    };
    walk(tree, '');
    minutesImportCategoryPath.value = paths;
    const published = listed.items.filter((row) => (row.status || '').toLowerCase() === 'published');
    published.sort((a, b) => {
      const aBv = minutesReaderFor(a.code) ? 0 : 1;
      const bBv = minutesReaderFor(b.code) ? 0 : 1;
      if (aBv !== bBv) return aBv - bBv;
      return a.name.localeCompare(b.name, 'tr');
    });
    minutesImportTemplates.value = published;
    prefer();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    minutesImportTemplatesLoading.value = false;
  }
}

function onMinutesTemplate(value: unknown) {
  minutesImportTemplateId.value = typeof value === 'string' ? value : null;
  void refreshMinutesPreview();
}

function onMinutesFile(value: File | File[] | null) {
  const file = Array.isArray(value) ? value[0] || null : value;
  if (file && !file.name.toLowerCase().endsWith('.docx')) {
    minutesImportFile.value = null;
    minutesImportPreview.value = null;
    toast.push({
      title: t('projectManagement.meeting.fromMinutesDocxOnly'),
      message: t('projectManagement.meeting.fromMinutesDocxOnly'),
      severity: 'error',
    });
    return;
  }
  if (file && file.size > 20 * 1024 * 1024) {
    minutesImportFile.value = null;
    minutesImportPreview.value = null;
    toast.push({
      title: t('documentIntelligence.errors.fileTooLarge', { max: 20 }),
      message: t('documentIntelligence.errors.fileTooLarge', { max: 20 }),
      severity: 'error',
    });
    return;
  }
  minutesImportFile.value = file;
  void refreshMinutesPreview();
}

async function refreshMinutesPreview() {
  const file = minutesImportFile.value;
  const template = selectedMinutesTemplate.value;
  if (!file || !template) {
    minutesImportPreview.value = null;
    return;
  }
  minutesImportBusy.value = true;
  try {
    minutesImportPreview.value = await parseMinutesDocx(file, template.code);
  } catch (error) {
    minutesImportPreview.value = null;
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    minutesImportBusy.value = false;
  }
}

function minutesWarningText(code: string): string {
  const key = {
    noName: 'projectManagement.meeting.fromMinutesWarnNoName',
    noDate: 'projectManagement.meeting.fromMinutesWarnNoDate',
    noTime: 'projectManagement.meeting.fromMinutesWarnNoTime',
    noTopics: 'projectManagement.meeting.fromMinutesWarnNoTopics',
    noReader: 'projectManagement.meeting.fromMinutesWarnNoReader',
  }[code];
  return key ? t(key) : code;
}

async function fileToBase64(file: File): Promise<string> {
  const dataUrl = await new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result || ''));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(file);
  });
  return dataUrl.includes(',') ? dataUrl.split(',')[1] : dataUrl;
}

async function saveMinutesImport() {
  const file = minutesImportFile.value;
  const preview = minutesImportPreview.value;
  if (!file || !preview || !selectedMinutesTemplate.value) return;
  minutesImportBusy.value = true;
  try {
    const { hubId, folderId } = await ensureProjectMeetingsFolder(
      props.projectId,
      props.projectCode,
      props.hubFolderId,
    );
    if (hubId && hubId !== (props.hubFolderId || '').trim()) emit('hubReady', hubId);
    const stored = await diCreateFileResource({
      parentId: folderId,
      name: file.name,
      originalFileName: file.name,
      content: await fileToBase64(file),
      mimeType: file.type || 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
      extension: 'docx',
      size: file.size,
      tags: await resolvePmLibraryAutoTags([PM_LIBRARY_MEETINGS_FOLDER]),
    });
    const attendees = preview.participants
      .map((row) => (row.organization ? `${row.name} (${row.organization})` : row.name))
      .join(', ');
    const created = await pmCreateMeeting(props.projectId, {
      name: preview.name || fileTitle(file.name),
      startAt: preview.startAt,
      endAt: preview.endAt,
      heldAt: preview.startAt,
      status: 'held',
      minutesResourceId: stored.id,
      location: preview.location || null,
      attendees: attendees || null,
      agenda: preview.topics ? preview.topics.slice(0, 400) : null,
    });
    if (preview.participants.length) {
      const people = await pmListProjectMeetingPeople(props.projectId);
      const byName = new Map(people.map((row) => [row.name.toLocaleLowerCase('tr'), row]));
      for (const row of preview.participants) {
        let person = byName.get(row.name.toLocaleLowerCase('tr'));
        if (!person) {
          person = await pmCreateMeetingPerson(props.projectId, {
            name: row.name,
            organization: row.organization || null,
          });
          byName.set(person.name.toLocaleLowerCase('tr'), person);
        }
        await pmCreateMeetingAttendance(created.id, {
          kind: 'external',
          personId: person.id,
          displayName: person.name,
          presence: 'attended',
          expected: true,
          attended: true,
        });
      }
    }
    for (const row of preview.actions) {
      await pmCreateMeetingAction(created.id, {
        title: row.title,
        code: row.code || null,
        dueDate: row.dueDate ? `${row.dueDate}T00:00:00.000Z` : null,
        status: 'open',
        targets: row.firms.map((firm) => ({ kind: 'organization', organization: firm, name: firm })),
      });
    }
    minutesImportOpen.value = false;
    resetMinutesImport();
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.meeting.fromMinutesSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    minutesImportBusy.value = false;
  }
}

function openCreateSeries(start?: Date, end?: Date) {
  editingSeriesId.value = null;
  const range = start && end ? { start, end } : nextHourRange();
  const form = emptySeriesForm();
  form.firstStart = pmDateTimeInput(range.start.toISOString());
  form.startTime = padTime(range.start);
  form.weekday = isoWeekdayFromInput(form.firstStart) || 1;
  form.durationMinutes = durationMinutes(range.start.toISOString(), range.end.toISOString());
  form.until = defaultUntil(range.start);
  seriesForm.value = form;
  seriesDialog.value = true;
}

async function openEditMeeting(row: PmMeeting, tab: MeetingDialogTab = 'event') {
  loadedMeeting.value = row;
  editingMeetingId.value = row.id;
  meetingTab.value = tab === 'actions' && !row.id ? 'event' : tab;
  meetingForm.value = {
    name: row.name,
    startAt: pmDateTimeInput(meetingStart(row)),
    endAt: pmDateTimeInput(meetingEnd(row)),
    wbsId: row.wbsId || '',
    location: row.location || '',
    meetingUrl: row.meetingUrl || '',
    attendees: row.attendees || '',
    note: row.note || '',
    status: meetingStatus(row),
    cancelReason: row.cancelReason || '',
  };
  agendaDoc.value = emptyMeetingDoc(row.agenda || '');
  minutesDoc.value = emptyMeetingDoc();
  draftActions.value = [];
  sessionActions.value = [...(row.actions ?? [])];
  void seedAttendance(row.attendance || []);
  meetingDialog.value = true;
  await Promise.all([
    hydrateMeetingDoc(agendaDoc, row.agendaResourceId || '', row.id),
    hydrateMeetingDoc(minutesDoc, row.minutesResourceId || '', row.id),
  ]);
}

function openEditSeries(row: PmMeetingSeries) {
  editingSeriesId.value = row.id;
  seriesForm.value = {
    name: row.name,
    wbsId: row.wbsId || '',
    weekday: row.weekday || 1,
    startTime: row.startTime || '09:00',
    durationMinutes: row.durationMinutes || 60,
    firstStart: pmDateTimeInput(row.anchorStart),
    until: pmDateInput(row.until),
    location: row.location || '',
    meetingUrl: row.meetingUrl || '',
    agenda: row.agenda || '',
    attendees: row.attendees || '',
    note: row.note || '',
  };
  seriesDialog.value = true;
}

function actionTargetsOf(row: PmMeetingAction): PmMeetingActionTarget[] {
  if (row.targets?.length) return row.targets;
  if (row.ownerKind === 'external' && row.ownerPersonId) {
    return [{ kind: 'external', personId: row.ownerPersonId, name: row.ownerName }];
  }
  if (row.ownerKind === 'user' && row.ownerUserId) {
    return [{ kind: 'user', userId: row.ownerUserId, name: row.ownerName }];
  }
  return [];
}

function openCreateAction(meeting: PmMeeting) {
  editingActionId.value = null;
  actionMeetingId.value = meeting.id;
  actionForm.value = {
    ...emptyActionForm(),
    wbsId: meeting.wbsId || '',
  };
  void loadProjectPeople();
  actionDialog.value = true;
}

async function openEditAction(row: PmMeetingAction) {
  editingActionId.value = row.id;
  actionMeetingId.value = row.meetingId;
  const targets = actionTargetsOf(row);
  const userIds = targets.filter((item) => item.kind === 'user' && item.userId).map((item) => item.userId as string);
  const personIds = targets.filter((item) => item.kind === 'external' && item.personId).map((item) => item.personId as string);
  const organizations = targets
    .filter((item) => item.kind === 'organization')
    .map((item) => (item.organization || item.name || '').trim())
    .filter(Boolean);
  actionForm.value = {
    title: row.title,
    code: row.code || '',
    userIds,
    personIds,
    organizations,
    dueDate: pmDateInput(row.dueDate),
    status: (row.status as PmMeetingActionStatus) || 'open',
    wbsId: row.wbsId || '',
    note: row.note || '',
  };
  actionDialog.value = true;
  await loadProjectPeople();
  await actionUserPicker.ensureSelectedLabels(userIds);
}

function pickDocument(resource: DiResource) {
  const doc = pickTarget.value === 'agenda' ? agendaDoc : minutesDoc;
  doc.value.resourceId = resource.id;
  doc.value.resourceName = diPageResourceLabel(resource) || resource.id;
  doc.value.canSync = false;
  doc.value.version = 0;
}

function clearMeetingDoc(kind: MeetingDocKind) {
  const doc = kind === 'agenda' ? agendaDoc : minutesDoc;
  doc.value.resourceId = '';
  doc.value.resourceName = '';
  doc.value.canSync = false;
  doc.value.version = 0;
}

function openPick(kind: MeetingDocKind) {
  pickTarget.value = kind;
  pickOpen.value = true;
}

function excerpt(text: string): string | null {
  const value = text.trim();
  if (!value) return null;
  return value.length > 400 ? `${value.slice(0, 397)}...` : value;
}

function meetingPayload(agendaResourceId: string | null, minutesResourceId: string | null) {
  const start = pmDateTimePayload(meetingForm.value.startAt);
  const end = pmDateTimePayload(meetingForm.value.endAt);
  const row = editingMeeting.value;
  const detach = Boolean(row?.seriesId) && !row?.detached && timesChanged(row);
  return {
    name: meetingForm.value.name.trim(),
    startAt: start,
    endAt: end,
    heldAt: start,
    status: meetingForm.value.status,
    agendaResourceId: agendaResourceId ?? '',
    minutesResourceId: minutesResourceId ?? '',
    wbsId: meetingForm.value.wbsId || null,
    attendees: meetingForm.value.attendees.trim() || null,
    note: meetingForm.value.note.trim() || null,
    location: meetingForm.value.location.trim() || null,
    meetingUrl: meetingForm.value.meetingUrl.trim() || null,
    agenda: excerpt(agendaDoc.value.body),
    cancelReason: meetingForm.value.status === 'cancelled' ? meetingForm.value.cancelReason.trim() : null,
    detached: detach ? true : undefined,
  };
}

function seriesPayload() {
  const firstStart = pmDateTimePayload(seriesForm.value.firstStart) || new Date().toISOString();
  const weekday = editingSeriesId.value ? seriesForm.value.weekday : derivedWeekday.value || 1;
  const startTime = editingSeriesId.value ? seriesForm.value.startTime : padTime(new Date(firstStart));
  const until = pmDatePayload(seriesForm.value.until) || firstStart;
  return {
    name: seriesForm.value.name.trim(),
    wbsId: seriesForm.value.wbsId || null,
    weekday,
    startTime,
    durationMinutes: Number(seriesForm.value.durationMinutes) || 60,
    firstStart,
    until,
    location: seriesForm.value.location.trim() || null,
    meetingUrl: seriesForm.value.meetingUrl.trim() || null,
    agenda: seriesForm.value.agenda.trim() || null,
    note: seriesForm.value.note.trim() || null,
  };
}

async function actionPayload() {
  const userIds = (actionForm.value.userIds || []).filter(Boolean);
  await actionUserPicker.ensureSelectedLabels(userIds);
  const targets: PmMeetingActionTarget[] = [];
  for (const id of userIds) {
    const label = actionUserPicker.labelFor(id);
    targets.push({ kind: 'user', userId: id, name: label || id });
  }
  for (const id of (actionForm.value.personIds || []).filter(Boolean)) {
    const person = projectPeople.value.find((row) => row.id === id);
    targets.push({ kind: 'external', personId: id, name: person?.name || id });
  }
  const seenFirms = new Set<string>();
  for (const raw of actionForm.value.organizations) {
    const name = String(raw || '').trim();
    const key = name.toLocaleLowerCase('tr');
    if (!name || seenFirms.has(key)) continue;
    seenFirms.add(key);
    targets.push({ kind: 'organization', organization: name, name });
  }
  const ownerName = targets.map((item) => item.name).filter(Boolean).join(' / ') || null;
  return {
    title: actionForm.value.title.trim(),
    code: actionForm.value.code.trim() || null,
    targets,
    ownerName,
    dueDate: pmDatePayload(actionForm.value.dueDate),
    status: actionForm.value.status,
    wbsId: actionForm.value.wbsId || null,
    note: actionForm.value.note.trim() || null,
  };
}

function cloneAttendance(rows: PmMeetingAttendance[]) {
  return rows.map((row) => ({ ...row, presence: presenceOf(row) }));
}

function presenceOf(row: PmMeetingAttendance): PmAttendancePresence {
  const value = (row.presence || '').trim();
  if ((attendancePresenceValues as readonly string[]).includes(value)) return value as PmAttendancePresence;
  return row.attended ? 'attended' : 'invited';
}

function seedAttendance(rows: PmMeetingAttendance[]) {
  attendanceBaseline.value = cloneAttendance(rows);
  draftAttendance.value = cloneAttendance(rows);
  pendingInternalIds.value = [];
  pendingExternalIds.value = [];
}

const presenceItems = computed(() => attendancePresenceValues.map((value) => ({
  value,
  title: t(`projectManagement.meeting.presence${value.charAt(0).toUpperCase()}${value.slice(1)}`),
})));

const externalPickerItems = computed(() => {
  const taken = new Set(
    draftAttendance.value
      .filter((row) => row.kind === 'external' && row.personId)
      .map((row) => row.personId as string),
  );
  return projectPeople.value
    .filter((person) => !taken.has(person.id))
    .sort((a, b) => a.name.localeCompare(b.name, 'tr'));
});

async function loadProjectPeople() {
  if (!props.projectId) return;
  try {
    projectPeople.value = await pmListProjectMeetingPeople(props.projectId);
  } catch {
    projectPeople.value = [];
  }
}

watch(meetingTab, (tab) => {
  if (tab === 'people') void loadProjectPeople();
});

async function addPendingInternal() {
  const ids = [...pendingInternalIds.value];
  if (!ids.length) return;
  await internalPicker.ensureSelectedLabels(ids);
  const taken = new Set(
    draftAttendance.value
      .filter((row) => row.kind !== 'external' && row.userId)
      .map((row) => row.userId as string),
  );
  const added: PmMeetingAttendance[] = [];
  for (const id of ids) {
    if (taken.has(id)) continue;
    added.push({
      id: `draft-user-${id}`,
      projectId: props.projectId,
      meetingId: editingMeetingId.value || '',
      kind: 'user',
      userId: id,
      displayName: internalPicker.labelFor(id) || id,
      presence: 'invited',
      expected: true,
      attended: false,
    });
  }
  draftAttendance.value = [...draftAttendance.value, ...added];
  pendingInternalIds.value = [];
}

function addPendingExternal() {
  const ids = [...pendingExternalIds.value];
  if (!ids.length) return;
  const taken = new Set(
    draftAttendance.value
      .filter((row) => row.kind === 'external' && row.personId)
      .map((row) => row.personId as string),
  );
  const added: PmMeetingAttendance[] = [];
  for (const id of ids) {
    if (taken.has(id)) continue;
    const person = projectPeople.value.find((row) => row.id === id);
    added.push({
      id: `draft-external-${id}`,
      projectId: props.projectId,
      meetingId: editingMeetingId.value || '',
      kind: 'external',
      personId: id,
      displayName: person?.name || id,
      organization: person?.organization,
      email: person?.email,
      presence: 'invited',
      expected: true,
      attended: false,
    });
  }
  draftAttendance.value = [...draftAttendance.value, ...added];
  pendingExternalIds.value = [];
}

function dropDraftRow(row: PmMeetingAttendance) {
  draftAttendance.value = draftAttendance.value.filter((item) => item.id !== row.id);
}

function setPresence(row: PmMeetingAttendance, value: string) {
  const presence = presenceOf({ ...row, presence: value, attended: value === 'attended' });
  draftAttendance.value = draftAttendance.value.map((item) => (
    item.id === row.id
      ? { ...item, presence, expected: true, attended: presence === 'attended' }
      : item
  ));
}

async function persistAttendanceDraft(meetingId: string) {
  const baseline = attendanceBaseline.value;
  const draft = draftAttendance.value;
  const baseUsers = new Map(
    baseline.filter((row) => row.kind !== 'external' && row.userId).map((row) => [row.userId as string, row]),
  );
  for (const row of draft.filter((item) => item.kind !== 'external' && item.userId)) {
    const userId = row.userId as string;
    const existing = baseUsers.get(userId);
    const presence = presenceOf(row);
    if (!existing) {
      await internalPicker.ensureSelectedLabels([userId]);
      const created = await pmCreateMeetingAttendance(meetingId, {
        kind: 'user',
        userId,
        displayName: internalPicker.labelFor(userId) || row.displayName,
        presence,
      });
      attendanceBaseline.value = [...attendanceBaseline.value, created];
    } else if (presenceOf(existing) !== presence) {
      const updated = await pmUpdateMeetingAttendance(existing.id, { presence });
      attendanceBaseline.value = attendanceBaseline.value.map((item) => (item.id === existing.id ? updated : item));
    }
    baseUsers.delete(userId);
  }
  for (const leftover of baseUsers.values()) {
    await pmDeleteMeetingAttendance(leftover.id);
    attendanceBaseline.value = attendanceBaseline.value.filter((item) => item.id !== leftover.id);
  }

  const basePeople = new Map(
    baseline.filter((row) => row.kind === 'external' && row.personId).map((row) => [row.personId as string, row]),
  );
  for (const row of draft.filter((item) => item.kind === 'external' && item.personId)) {
    const personId = row.personId as string;
    const existing = basePeople.get(personId);
    const presence = presenceOf(row);
    if (!existing) {
      const created = await pmCreateMeetingAttendance(meetingId, {
        kind: 'external',
        personId,
        displayName: row.displayName,
        presence,
      });
      attendanceBaseline.value = [...attendanceBaseline.value, created];
    } else if (presenceOf(existing) !== presence) {
      const updated = await pmUpdateMeetingAttendance(existing.id, { presence });
      attendanceBaseline.value = attendanceBaseline.value.map((item) => (item.id === existing.id ? updated : item));
    }
    basePeople.delete(personId);
  }
  for (const leftover of basePeople.values()) {
    await pmDeleteMeetingAttendance(leftover.id);
    attendanceBaseline.value = attendanceBaseline.value.filter((item) => item.id !== leftover.id);
  }
}

async function hydrateMeetingDoc(
  doc: { value: MeetingDoc },
  resourceId: string,
  meetingId: string,
) {
  if (!resourceId) return;
  doc.value.resourceId = resourceId;
  doc.value.resourceName = resourceId;
  doc.value.loading = true;
  try {
    const md = await diGetMarkdownContent(resourceId);
    if (editingMeetingId.value !== meetingId) return;
    doc.value.body = md.content || doc.value.body;
    if (md.title) doc.value.resourceName = md.title;
    doc.value.canSync = true;
    doc.value.version = md.currentVersionNumber || 0;
    doc.value.source = 'write';
  } catch {
    if (editingMeetingId.value !== meetingId) return;
    doc.value.source = 'existing';
    const title = await resolveDocumentLabel(resourceId);
    if (editingMeetingId.value === meetingId) doc.value.resourceName = title;
  } finally {
    if (editingMeetingId.value === meetingId) doc.value.loading = false;
  }
}

async function ensureOfficialPage(doc: MeetingDoc, title: string): Promise<{ id: string; name: string }> {
  if (doc.canSync && doc.resourceId) {
    const updated = await diUpdateMarkdown(doc.resourceId, {
      title,
      content: doc.body,
      expectedVersionNumber: doc.version,
      isDraft: false,
    });
    doc.version = updated.currentVersionNumber || doc.version;
    return { id: updated.id, name: diPageResourceLabel(updated) || title };
  }

  const { hubId, folderId } = await ensureProjectMeetingsFolder(
    props.projectId,
    props.projectCode,
    props.hubFolderId,
  );
  if (hubId && hubId !== (props.hubFolderId || '').trim()) emit('hubReady', hubId);
  const created = await diCreateMarkdown({
    parentId: folderId,
    title,
    content: doc.body,
    isDraft: false,
    tags: await resolvePmLibraryAutoTags([PM_LIBRARY_MEETINGS_FOLDER]),
  });
  doc.canSync = true;
  doc.version = created.currentVersionNumber || 0;
  return { id: created.id, name: diPageResourceLabel(created) || title };
}

async function persistMeetingDoc(kind: MeetingDocKind): Promise<string | null> {
  const doc = kind === 'agenda' ? agendaDoc.value : minutesDoc.value;
  if (doc.source === 'existing') return doc.resourceId.trim() || null;
  if (!doc.body.trim()) return doc.resourceId.trim() || null;
  const name = meetingForm.value.name.trim();
  const title = t(
    kind === 'agenda' ? 'projectManagement.meeting.agendaPageTitle' : 'projectManagement.meeting.minutesPageTitle',
    { name },
  );
  const page = await ensureOfficialPage(doc, title);
  doc.resourceId = page.id;
  doc.resourceName = page.name;
  return page.id;
}

async function saveMeeting() {
  if (!canSaveMeeting.value) return;
  saving.value = true;
  try {
    const agendaResourceId = await persistMeetingDoc('agenda');
    const minutesResourceId = await persistMeetingDoc('minutes');
    const payload = meetingPayload(agendaResourceId, minutesResourceId);
    let meetingId = editingMeetingId.value;
    if (meetingId) await pmUpdateMeeting(meetingId, payload);
    else {
      const created = await pmCreateMeeting(props.projectId, payload);
      meetingId = created.id;
    }
    if (meetingId) {
      await persistAttendanceDraft(meetingId);
      rememberAttendance(meetingId, cloneAttendance(attendanceBaseline.value));
      await persistDraftActions(meetingId);
    }
    meetingDialog.value = false;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    saving.value = false;
  }
}

async function saveSeries() {
  if (!canSaveSeries.value) return;
  saving.value = true;
  try {
    const body = seriesPayload();
    if (editingSeriesId.value) {
      const { firstStart, ...update } = body;
      void firstStart;
      await pmUpdateMeetingSeries(editingSeriesId.value, update);
    } else {
      await pmCreateMeetingSeries(props.projectId, body);
    }
    seriesDialog.value = false;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingSeriesSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    saving.value = false;
  }
}

function draftActionRow(id: string | undefined, payload: Awaited<ReturnType<typeof actionPayload>>): PmMeetingAction {
  const open = payload.status !== 'done' && payload.status !== 'waived';
  const only = payload.targets?.length === 1 ? payload.targets[0] : null;
  return {
    id: id || `draft-action-${draftActions.value.length + 1}-${Date.now()}`,
    projectId: props.projectId,
    meetingId: '',
    title: payload.title,
    code: payload.code,
    targets: payload.targets || [],
    ownerName: payload.ownerName,
    ownerKind: only?.kind || null,
    ownerUserId: only?.kind === 'user' ? only.userId : null,
    ownerPersonId: only?.kind === 'external' ? only.personId : null,
    dueDate: payload.dueDate,
    status: payload.status || 'open',
    wbsId: payload.wbsId,
    note: payload.note,
    open,
    overdue: false,
    unbound: false,
  };
}

async function persistDraftActions(meetingId: string) {
  if (meetingForm.value.status === 'cancelled' || draftActions.value.length === 0) {
    draftActions.value = [];
    return;
  }
  for (const row of draftActions.value) {
    await pmCreateMeetingAction(meetingId, {
      title: row.title,
      code: row.code || null,
      targets: row.targets || [],
      dueDate: row.dueDate || null,
      status: row.status,
      wbsId: row.wbsId || null,
      note: row.note || null,
    });
  }
  draftActions.value = [];
}

async function saveAction() {
  if (!canSaveAction.value) return;
  if (!actionMeetingId.value) {
    const row = draftActionRow(editingActionId.value || undefined, await actionPayload());
    if (editingActionId.value) {
      draftActions.value = draftActions.value.map((item) => (item.id === editingActionId.value ? row : item));
    } else {
      draftActions.value = [...draftActions.value, row];
    }
    actionDialog.value = false;
    return;
  }
  saving.value = true;
  try {
    const payload = await actionPayload();
    const saved = editingActionId.value
      ? await pmUpdateMeetingAction(editingActionId.value, payload)
      : await pmCreateMeetingAction(actionMeetingId.value, payload);
    upsertSessionAction(saved);
    actionDialog.value = false;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingActionSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    saving.value = false;
  }
}

async function markDone(row: PmMeetingAction) {
  if (row.id.startsWith('draft-action-')) {
    draftActions.value = draftActions.value.map((item) => (
      item.id === row.id ? { ...item, status: 'done', open: false } : item
    ));
    return;
  }
  closingId.value = row.id;
  try {
    const saved = await pmUpdateMeetingAction(row.id, { status: 'done' });
    upsertSessionAction(saved);
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingActionSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    closingId.value = null;
  }
}

async function setMeetingStatus(row: PmMeeting, status: PmMeetingStatus, cancelReason?: string | null) {
  statusBusyId.value = row.id;
  try {
    const reason = status === 'cancelled' ? (cancelReason?.trim() ?? '') : null;
    await pmUpdateMeeting(row.id, { status, cancelReason: reason });
    meetingForm.value.status = status;
    meetingForm.value.cancelReason = reason || '';
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message:
        status === 'cancelled'
          ? t('projectManagement.notify.meetingCancelled')
          : status === 'held'
            ? t('projectManagement.notify.meetingHeld')
            : t('projectManagement.notify.meetingSaved'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.saveFailed');
  } finally {
    statusBusyId.value = null;
  }
}

async function executeCancelOccurrence() {
  if (!cancelTarget.value) return;
  const row = cancelTarget.value;
  const reason = cancelReasonDraft.value;
  cancelTarget.value = null;
  cancelReasonDraft.value = '';
  await setMeetingStatus(row, 'cancelled', reason);
}

async function executeDeleteMeeting() {
  if (!deleteMeetingTarget.value) return;
  deleting.value = true;
  try {
    await pmDeleteMeeting(deleteMeetingTarget.value.id);
    deleteMeetingTarget.value = null;
    meetingDialog.value = false;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingDeleted'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.deleteFailed');
  } finally {
    deleting.value = false;
  }
}

async function executeDeleteSeries() {
  if (!deleteSeriesTarget.value) return;
  deleting.value = true;
  try {
    await pmDeleteMeetingSeries(deleteSeriesTarget.value.id);
    deleteSeriesTarget.value = null;
    seriesDialog.value = false;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingSeriesDeleted'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.deleteFailed');
  } finally {
    deleting.value = false;
  }
}

function addActionFromDialog() {
  if (meetingForm.value.status === 'cancelled') return;
  if (editingMeeting.value) {
    openCreateAction(editingMeeting.value);
    return;
  }
  editingActionId.value = null;
  actionMeetingId.value = null;
  actionForm.value = {
    ...emptyActionForm(),
    wbsId: meetingForm.value.wbsId || '',
  };
  actionDialog.value = true;
}

function markEditingHeld() {
  if (editingMeeting.value) void setMeetingStatus(editingMeeting.value, 'held');
}

function askCancelEditing() {
  cancelReasonDraft.value = meetingForm.value.cancelReason || editingMeeting.value?.cancelReason || '';
  cancelTarget.value = editingMeeting.value;
}

function askDeleteEditing() {
  deleteMeetingTarget.value = editingMeeting.value;
}

function onDeleteMeetingDialog(open: boolean) {
  if (!open) deleteMeetingTarget.value = null;
}

function onDeleteSeriesDialog(open: boolean) {
  if (!open) deleteSeriesTarget.value = null;
}

function onCancelDialog(open: boolean) {
  if (!open) {
    cancelTarget.value = null;
    cancelReasonDraft.value = '';
  }
}

function onDeleteActionDialog(open: boolean) {
  if (!open) deleteActionTarget.value = null;
}

async function executeDeleteAction() {
  if (!deleteActionTarget.value) return;
  if (deleteActionTarget.value.id.startsWith('draft-action-')) {
    draftActions.value = draftActions.value.filter((item) => item.id !== deleteActionTarget.value?.id);
    deleteActionTarget.value = null;
    return;
  }
  deleting.value = true;
  try {
    const removedId = deleteActionTarget.value.id;
    await pmDeleteMeetingAction(removedId);
    removeSessionAction(removedId);
    deleteActionTarget.value = null;
    toast.push({
      title: t('projectManagement.notify.successTitle'),
      message: t('projectManagement.notify.meetingActionDeleted'),
      severity: 'success',
    });
    notifyChanged();
  } catch (error) {
    panelError(error, 'projectManagement.errors.deleteFailed');
  } finally {
    deleting.value = false;
  }
}

async function openFocusedMeeting(focus: { id: string; n: number; tab?: MeetingDialogTab } | null | undefined) {
  if (!focus?.id) return;
  try {
    const meeting = await pmGetMeeting(focus.id);
    await openEditMeeting(meeting, focus.tab ?? 'actions');
  } catch (error) {
    panelError(error, 'projectManagement.errors.loadFailed');
    emit('closed');
  }
}

watch(meetingDialog, (open, wasOpen) => {
  if (wasOpen && !open) emit('closed');
});

onMounted(() => {
  void loadSummary();
  if (surface.value === 'list') void loadAdhoc();
  if (surface.value === 'minutes') void loadMinutes();
  void openFocusedMeeting(props.meetingFocus);
});

watch(
  () => props.meetingFocus?.n,
  () => {
    void openFocusedMeeting(props.meetingFocus);
  },
);

watch(
  () => props.projectId,
  () => {
    void reloadViews();
  },
);

watch(surface, (value) => {
  if (value === 'list') void loadAdhoc();
  if (value === 'minutes') void loadMinutes();
});

watch([adhocPage, adhocItemsPerPage], () => {
  if (surface.value === 'list') void loadAdhoc();
});

watch([adhocSearch, adhocFrom, adhocTo], () => {
  if (surface.value !== 'list') return;
  if (adhocPage.value !== 1) adhocPage.value = 1;
  else void loadAdhoc();
});

watch([occurrencePage, occurrenceItemsPerPage], () => {
  if (occurrenceDialog.value) void loadOccurrences();
});

watch([minutesPage, minutesItemsPerPage], () => {
  if (surface.value === 'minutes') void loadMinutes();
});

watch([minutesSearch, minutesFrom, minutesTo, minutesPile, minutesSeriesId], () => {
  if (surface.value !== 'minutes') return;
  if (minutesPage.value !== 1) minutesPage.value = 1;
  else void loadMinutes();
});
</script>

<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div class="text-body-2 text-medium-emphasis">{{ t('projectManagement.meeting.hint') }}</div>
      <div class="d-flex flex-wrap ga-2 align-center">
        <v-btn-toggle v-model="surface" mandatory density="compact" color="primary" divided>
          <v-btn value="calendar" class="text-none" size="small">
            {{ t('projectManagement.meeting.viewCalendar') }}
          </v-btn>
          <v-btn value="list" class="text-none" size="small">
            {{ t('projectManagement.meeting.viewList') }}
          </v-btn>
          <v-btn value="minutes" class="text-none" size="small">
            {{ t('projectManagement.meeting.viewMinutes') }}
          </v-btn>
        </v-btn-toggle>
        <v-btn variant="tonal" @click="openCreateSeries()">
          <PlusIcon size="18" class="mr-1" />
          {{ t('projectManagement.meeting.newSeries') }}
        </v-btn>
        <v-btn color="primary" @click="openCreateMeeting()">
          <PlusIcon size="18" class="mr-1" />
          {{ t('projectManagement.meeting.new') }}
        </v-btn>
        <v-btn variant="tonal" @click="openMinutesImport()">
          <FileTextIcon size="18" class="mr-1" />
          {{ t('projectManagement.meeting.fromMinutes') }}
        </v-btn>
      </div>
    </div>

    <div class="d-flex flex-wrap ga-2 mb-4">
      <v-chip size="small" color="info" variant="tonal">
        {{ t('projectManagement.meeting.open') }} · {{ openCount }}
      </v-chip>
      <v-chip size="small" :color="overdueCount ? 'error' : 'success'" variant="tonal">
        {{ t('projectManagement.meeting.overdue') }} · {{ overdueCount }}
      </v-chip>
    </div>

    <div v-if="surface === 'calendar'" class="pm-calendar rounded-lg border mb-6">
      <v-progress-linear v-if="calendarLoading || summaryLoading" indeterminate />
      <ClientOnly>
        <FullCalendar :options="calendarOptions" />
      </ClientOnly>
    </div>

    <template v-else-if="surface === 'list'">
      <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
        <div class="text-subtitle-1">{{ t('projectManagement.meeting.seriesRegister') }}</div>
      </div>
      <v-data-table
        :headers="seriesHeaders"
        :items="seriesRows"
        :loading="summaryLoading"
        item-value="id"
        density="comfortable"
        hover
        class="rounded-lg border mb-8"
        :items-per-page="25"
        :items-per-page-options="pageSizeOptions"
        @click:row="onSeriesRow"
      >
        <template #item.name="{ item }">
          <div class="font-weight-medium">{{ item.name }}</div>
          <div class="text-caption text-medium-emphasis">{{ wbsName(item.wbsId) }}</div>
        </template>
        <template #item.weekday="{ item }">
          {{ weekdayLabel(item.weekday) }}
        </template>
        <template #item.startTime="{ item }">
          {{ item.startTime }} · {{ item.durationMinutes }}′
        </template>
        <template #item.until="{ item }">
          {{ formatPmDateOrDash(item.until) }}
        </template>
        <template #item.openActionCount="{ item }">
          <v-chip size="small" :color="item.openActionCount ? 'info' : 'success'" variant="tonal">
            {{ item.openActionCount || 0 }}
          </v-chip>
        </template>
        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1" @click.stop>
            <v-btn size="small" variant="text" @click="openOccurrenceDialog(item)">
              {{ t('projectManagement.meeting.openOccurrences') }}
            </v-btn>
            <v-btn size="small" variant="text" @click="openEditSeries(item)">{{ t('projectManagement.edit') }}</v-btn>
            <v-btn icon size="small" variant="text" color="error" @click="deleteSeriesTarget = item">
              <TrashIcon size="18" />
            </v-btn>
          </div>
        </template>
        <template #no-data>
          <div class="text-center py-8 text-medium-emphasis">{{ t('projectManagement.meeting.emptySeries') }}</div>
        </template>
      </v-data-table>

      <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
        <div class="text-subtitle-1">{{ t('projectManagement.meeting.adhocRegister') }}</div>
      </div>
      <div class="d-flex flex-wrap ga-2 mb-3 align-center">
        <v-text-field
          v-model="adhocSearch"
          :label="t('projectManagement.meeting.search')"
          density="comfortable"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
          style="max-width: 280px"
        />
        <v-text-field
          v-model="adhocFrom"
          type="date"
          :label="t('projectManagement.meeting.windowFrom')"
          density="comfortable"
          hide-details
          style="max-width: 180px"
        />
        <v-text-field
          v-model="adhocTo"
          type="date"
          :label="t('projectManagement.meeting.windowTo')"
          density="comfortable"
          hide-details
          clearable
          style="max-width: 180px"
        />
      </div>
      <v-data-table-server
        v-model:page="adhocPage"
        v-model:items-per-page="adhocItemsPerPage"
        :headers="adhocHeaders"
        :items="adhocItems"
        :items-length="adhocTotal"
        :items-per-page-options="pageSizeOptions"
        :loading="adhocLoading"
        item-value="id"
        density="comfortable"
        hover
        class="rounded-lg border mb-6"
        @click:row="onAdhocRow"
      >
        <template #item.startAt="{ item }">
          {{ formatPmDateTime(meetingStart(item)) || t('projectManagement.meeting.noDate') }}
        </template>
        <template #item.name="{ item }">
          <div class="font-weight-medium">{{ item.name }}</div>
          <div class="text-caption text-medium-emphasis">{{ wbsName(item.wbsId) }}</div>
        </template>
        <template #item.status="{ item }">
          <v-chip size="small" :color="eventStatusColor(item.status)" variant="tonal">
            {{ eventStatusLabel(item.status) }}
          </v-chip>
        </template>
        <template #item.agenda="{ item }">
          <NuxtLink
            v-if="item.agendaResourceId"
            :to="resourceHref(item.agendaResourceId)"
            class="text-primary"
            @click.stop
          >
            {{ t('projectManagement.meeting.agenda') }}
          </NuxtLink>
          <span v-else class="text-medium-emphasis">{{ t('projectManagement.meeting.noAgenda') }}</span>
        </template>
        <template #item.minutes="{ item }">
          <NuxtLink
            v-if="item.minutesResourceId"
            :to="resourceHref(item.minutesResourceId)"
            class="text-primary"
            @click.stop
          >
            {{ t('projectManagement.meeting.minutes') }}
          </NuxtLink>
          <span v-else class="text-medium-emphasis">{{ t('projectManagement.meeting.noMinutes') }}</span>
        </template>
        <template #item.openActionCount="{ item }">
          <v-chip size="small" :color="item.openActionCount ? 'info' : 'success'" variant="tonal">
            {{ item.openActionCount || 0 }}
          </v-chip>
        </template>
        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1" @click.stop>
            <v-btn size="small" variant="text" @click="openEditMeeting(item)">{{ t('projectManagement.edit') }}</v-btn>
            <v-btn icon size="small" variant="text" color="error" @click="deleteMeetingTarget = item">
              <TrashIcon size="18" />
            </v-btn>
          </div>
        </template>
        <template #no-data>
          <div class="text-center py-8 text-medium-emphasis">{{ t('projectManagement.meeting.emptyAdhoc') }}</div>
        </template>
      </v-data-table-server>
    </template>

    <template v-else-if="surface === 'minutes'">
      <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-3">
        <div class="text-subtitle-1">{{ t('projectManagement.meeting.minutesRegister') }}</div>
        <v-btn color="primary" variant="tonal" @click="startWriteMinutes">
          {{ t('projectManagement.meeting.writeMinutes') }}
        </v-btn>
      </div>
      <div class="d-flex flex-wrap ga-2 mb-3 align-center">
        <v-chip :variant="minutesPile === 'present' ? 'flat' : 'tonal'" @click="minutesPile = 'present'">
          {{ t('projectManagement.meeting.minutesPresent') }}
        </v-chip>
        <v-chip
          color="warning"
          :variant="minutesPile === 'missing' ? 'flat' : 'tonal'"
          @click="minutesPile = 'missing'"
        >
          {{ t('projectManagement.meeting.minutesMissing') }}
        </v-chip>
        <v-text-field
          v-model="minutesSearch"
          :label="t('projectManagement.meeting.search')"
          density="comfortable"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
          style="max-width: 280px"
        />
        <v-text-field
          v-model="minutesFrom"
          type="date"
          :label="t('projectManagement.meeting.windowFrom')"
          density="comfortable"
          hide-details
          style="max-width: 180px"
        />
        <v-text-field
          v-model="minutesTo"
          type="date"
          :label="t('projectManagement.meeting.windowTo')"
          density="comfortable"
          hide-details
          clearable
          style="max-width: 180px"
        />
        <v-select
          v-model="minutesSeriesId"
          :items="minutesSeriesItems"
          :label="t('projectManagement.meeting.seriesFilter')"
          density="comfortable"
          hide-details
          style="max-width: 240px"
        />
      </div>
      <v-data-table-server
        v-model:page="minutesPage"
        v-model:items-per-page="minutesItemsPerPage"
        :headers="minutesHeaders"
        :items="minutesItems"
        :items-length="minutesTotal"
        :items-per-page-options="pageSizeOptions"
        :loading="minutesLoading"
        item-value="id"
        density="comfortable"
        hover
        class="rounded-lg border mb-6"
        @click:row="onMinutesRow"
      >
        <template #item.startAt="{ item }">
          {{ formatPmDateTime(meetingStart(item)) || t('projectManagement.meeting.noDate') }}
        </template>
        <template #item.name="{ item }">
          <div class="font-weight-medium">{{ item.name }}</div>
          <div class="text-caption text-medium-emphasis">{{ wbsName(item.wbsId) }}</div>
        </template>
        <template #item.series="{ item }">
          {{ item.seriesId && !item.detached ? seriesName(item.seriesId) : '—' }}
        </template>
        <template #item.status="{ item }">
          <v-chip size="small" :color="eventStatusColor(item.status)" variant="tonal">
            {{ eventStatusLabel(item.status) }}
          </v-chip>
        </template>
        <template #item.minutes="{ item }">
          <NuxtLink
            v-if="item.minutesResourceId"
            :to="resourceHref(item.minutesResourceId)"
            class="text-primary"
            @click.stop
          >
            {{ t('projectManagement.meeting.minutes') }}
          </NuxtLink>
          <span v-else class="text-medium-emphasis">{{ t('projectManagement.meeting.noMinutes') }}</span>
        </template>
        <template #item.openActionCount="{ item }">
          <v-chip size="small" :color="item.openActionCount ? 'info' : 'success'" variant="tonal">
            {{ item.openActionCount || 0 }}
          </v-chip>
        </template>
        <template #item.actions="{ item }">
          <div class="d-flex justify-end ga-1" @click.stop>
            <v-btn size="small" variant="text" @click="openEditMeeting(item, 'minutes')">
              {{
                item.minutesResourceId
                  ? t('projectManagement.edit')
                  : t('projectManagement.meeting.writeMinutes')
              }}
            </v-btn>
            <v-btn icon size="small" variant="text" color="error" @click="deleteMeetingTarget = item">
              <TrashIcon size="18" />
            </v-btn>
          </div>
        </template>
        <template #no-data>
          <div class="text-center py-8 text-medium-emphasis">
            {{
              minutesPile === 'missing'
                ? t('projectManagement.meeting.emptyMinutesMissing')
                : t('projectManagement.meeting.emptyMinutesPresent')
            }}
          </div>
        </template>
      </v-data-table-server>
    </template>

    <v-dialog v-model="occurrenceDialog" max-width="980" scrollable>
      <v-card rounded="lg">
        <v-card-title>{{ t('projectManagement.meeting.occurrencesTitle') }}</v-card-title>
        <v-card-subtitle>{{ occurrenceSeries?.name }}</v-card-subtitle>
        <v-card-text>
          <v-data-table-server
            v-model:page="occurrencePage"
            v-model:items-per-page="occurrenceItemsPerPage"
            :headers="occurrenceHeaders"
            :items="occurrenceItems"
            :items-length="occurrenceTotal"
            :items-per-page-options="pageSizeOptions"
            :loading="occurrenceLoading"
            item-value="id"
            density="comfortable"
            hover
            class="rounded-lg border"
            @click:row="onOccurrenceRow"
          >
            <template #item.startAt="{ item }">
              {{ formatPmDateTime(meetingStart(item)) || t('projectManagement.meeting.noDate') }}
            </template>
            <template #item.status="{ item }">
              <v-chip size="small" :color="eventStatusColor(item.status)" variant="tonal">
                {{ eventStatusLabel(item.status) }}
              </v-chip>
            </template>
            <template #item.agenda="{ item }">
              <NuxtLink
                v-if="item.agendaResourceId"
                :to="resourceHref(item.agendaResourceId)"
                class="text-primary"
                @click.stop
              >
                {{ t('projectManagement.meeting.agenda') }}
              </NuxtLink>
              <span v-else class="text-medium-emphasis">{{ t('projectManagement.meeting.noAgenda') }}</span>
            </template>
            <template #item.minutes="{ item }">
              <NuxtLink
                v-if="item.minutesResourceId"
                :to="resourceHref(item.minutesResourceId)"
                class="text-primary"
                @click.stop
              >
                {{ t('projectManagement.meeting.minutes') }}
              </NuxtLink>
              <span v-else class="text-medium-emphasis">{{ t('projectManagement.meeting.noMinutes') }}</span>
            </template>
            <template #item.openActionCount="{ item }">
              <v-chip size="small" :color="item.openActionCount ? 'info' : 'success'" variant="tonal">
                {{ item.openActionCount || 0 }}
              </v-chip>
            </template>
            <template #item.actions="{ item }">
              <div class="d-flex justify-end ga-1" @click.stop>
                <v-btn size="small" variant="text" @click="openEditMeeting(item)">{{ t('projectManagement.edit') }}</v-btn>
                <v-btn icon size="small" variant="text" color="error" @click="deleteMeetingTarget = item">
                  <TrashIcon size="18" />
                </v-btn>
              </div>
            </template>
            <template #no-data>
              <div class="text-center py-8 text-medium-emphasis">{{ t('projectManagement.meeting.empty') }}</div>
            </template>
          </v-data-table-server>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="occurrenceDialog = false">{{ t('projectManagement.cancel') }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="minutesImportOpen" max-width="720" scrollable>
      <v-card>
        <v-card-title class="text-h6">{{ t('projectManagement.meeting.fromMinutesTitle') }}</v-card-title>
        <v-card-text>
          <p class="text-body-2 text-medium-emphasis mb-4">{{ t('projectManagement.meeting.fromMinutesHint') }}</p>
          <v-file-input
            :model-value="minutesImportFile ? [minutesImportFile] : []"
            accept=".docx,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            :label="t('projectManagement.meeting.fromMinutesFile')"
            variant="outlined"
            density="comfortable"
            prepend-icon=""
            prepend-inner-icon="mdi-file-word-outline"
            hide-details="auto"
            class="mb-4"
            @update:model-value="onMinutesFile"
          />
          <v-select
            :model-value="minutesImportTemplateId"
            :items="minutesImportItems"
            :loading="minutesImportTemplatesLoading"
            :label="t('projectManagement.meeting.fromMinutesTemplate')"
            item-title="title"
            item-value="value"
            variant="outlined"
            density="comfortable"
            hide-details="auto"
            :no-data-text="t('projectManagement.meeting.fromMinutesNoTemplates')"
            @update:model-value="onMinutesTemplate"
          >
            <template #item="{ props: itemProps, item }">
              <v-list-item v-bind="itemProps" :subtitle="item.raw.subtitle" />
            </template>
          </v-select>
          <v-alert
            v-if="minutesImportPreview && !minutesImportPreview.readable"
            type="info"
            variant="tonal"
            class="mt-4"
            density="comfortable"
          >
            {{ t('projectManagement.meeting.fromMinutesNoReader') }}
          </v-alert>
          <v-sheet v-else-if="minutesImportPreview" border rounded class="pa-4 mt-4">
            <div class="text-subtitle-2 mb-2">{{ t('projectManagement.meeting.fromMinutesPreview') }}</div>
            <div class="font-weight-medium">{{ minutesImportPreview.name }}</div>
            <div class="text-body-2 text-medium-emphasis">
              {{ minutesImportPreview.startAt ? formatPmDateTime(minutesImportPreview.startAt) : t('projectManagement.meeting.noDate') }}
              <span v-if="minutesImportPreview.location"> · {{ minutesImportPreview.location }}</span>
            </div>
            <div class="text-body-2 mt-2">
              {{ t('projectManagement.meeting.fromMinutesParticipants') }} · {{ minutesImportPreview.participants.length }}
              · {{ t('projectManagement.meeting.fromMinutesActions') }} · {{ minutesImportPreview.actions.length }}
            </div>
            <ul v-if="minutesImportPreview.warnings.length" class="text-body-2 mt-2 pl-4">
              <li v-for="code in minutesImportPreview.warnings" :key="code">{{ minutesWarningText(code) }}</li>
            </ul>
          </v-sheet>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="minutesImportOpen = false">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn
            color="primary"
            :loading="minutesImportBusy"
            :disabled="!minutesImportFile || !minutesImportTemplateId || !minutesImportPreview"
            @click="saveMinutesImport"
          >
            {{ t('projectManagement.meeting.fromMinutesSave') }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="meetingDialog" max-width="960" scrollable>
      <v-card rounded="lg" class="pm-meeting-dialog">
        <v-card-title>
          {{ editingMeetingId ? t('projectManagement.meeting.edit') : t('projectManagement.meeting.new') }}
        </v-card-title>
        <v-card-subtitle class="pb-0">
          {{
            editingMeetingId
              ? t('projectManagement.meeting.dialog.subtitleEdit')
              : t('projectManagement.meeting.dialog.subtitleNew')
          }}
        </v-card-subtitle>
        <v-card-text>
          <div class="d-flex flex-column ga-3">
          <div v-if="editingMeeting" class="d-flex flex-wrap ga-2">
            <v-chip size="small" :color="eventStatusColor(meetingForm.status)" variant="tonal">
              {{ eventStatusLabel(meetingForm.status) }}
            </v-chip>
            <v-chip v-if="editingMeeting.seriesId" size="small" variant="tonal">
              {{ t('projectManagement.meeting.fromSeries') }} · {{ seriesName(editingMeeting.seriesId) }}
            </v-chip>
            <v-chip v-if="editingMeeting.detached" size="small" color="warning" variant="tonal">
              {{ t('projectManagement.meeting.detached') }}
            </v-chip>
          </div>

          <v-tabs v-model="meetingTab" color="primary" class="mb-2">
            <v-tab value="event">{{ t('projectManagement.meeting.tabEvent') }}</v-tab>
            <v-tab value="people">{{ t('projectManagement.meeting.tabPeople') }}</v-tab>
            <v-tab value="agenda">{{ t('projectManagement.meeting.tabAgenda') }}</v-tab>
            <v-tab value="minutes">{{ t('projectManagement.meeting.tabMinutes') }}</v-tab>
            <v-tab value="actions">{{ t('projectManagement.meeting.tabActions') }}</v-tab>
          </v-tabs>

          <v-window v-model="meetingTab">
            <v-window-item value="event">
              <div class="d-flex flex-column ga-4 pt-2">
                <v-text-field v-model="meetingForm.name" :label="t('projectManagement.fields.name')" density="comfortable" />
                <section>
                  <div class="text-subtitle-2 mb-2">{{ t('projectManagement.meeting.dialog.sectionWhen') }}</div>
                  <div class="d-flex flex-wrap ga-3">
                    <v-text-field
                      v-model="meetingForm.startAt"
                      type="datetime-local"
                      :label="t('projectManagement.meeting.startAt')"
                      density="comfortable"
                      class="flex-grow-1"
                    />
                    <v-text-field
                      v-model="meetingForm.endAt"
                      type="datetime-local"
                      :label="t('projectManagement.meeting.endAt')"
                      density="comfortable"
                      class="flex-grow-1"
                    />
                  </div>
                  <p v-if="isSeriesOccurrence" class="text-caption text-medium-emphasis mb-0">
                    {{ t('projectManagement.meeting.thisOnlyHint') }}
                  </p>
                </section>
                <section>
                  <div class="text-subtitle-2 mb-2">{{ t('projectManagement.meeting.dialog.sectionWhere') }}</div>
                  <v-select v-model="meetingForm.wbsId" :items="wbsItems" :label="t('projectManagement.fields.wbsCode')" density="comfortable" class="mb-3" />
                  <v-text-field v-model="meetingForm.location" :label="t('projectManagement.meeting.location')" density="comfortable" class="mb-3" />
                  <v-text-field v-model="meetingForm.meetingUrl" :label="t('projectManagement.meeting.meetingUrl')" density="comfortable" />
                </section>
                <v-textarea v-model="meetingForm.note" :label="t('projectManagement.meeting.note')" density="comfortable" rows="2" auto-grow />
                <section>
                  <div class="text-subtitle-2 mb-2">{{ t('projectManagement.meeting.dialog.sectionStatus') }}</div>
                  <div class="d-flex flex-wrap ga-2">
                    <v-card
                      v-for="choice in eventStatusChoices"
                      :key="choice.value"
                      :variant="meetingForm.status === choice.value ? 'tonal' : 'outlined'"
                      :color="meetingForm.status === choice.value ? choice.color : undefined"
                      rounded="lg"
                      class="pa-3"
                      role="button"
                      @click="meetingForm.status = choice.value"
                    >
                      <div class="d-flex align-center ga-2">
                        <v-icon :icon="choice.icon" size="20" />
                        <span class="font-weight-medium">{{ choice.title }}</span>
                      </div>
                    </v-card>
                  </div>
                  <v-textarea
                    v-if="meetingForm.status === 'cancelled'"
                    v-model="meetingForm.cancelReason"
                    :label="t('projectManagement.meeting.cancelReason')"
                    :hint="t('projectManagement.meeting.cancelReasonHint')"
                    persistent-hint
                    density="comfortable"
                    rows="2"
                    auto-grow
                    class="mt-3"
                  />
                </section>
              </div>
            </v-window-item>

            <v-window-item value="people">
              <div class="d-flex flex-column ga-4 pt-2">
                <p class="text-caption text-medium-emphasis mb-0">{{ t('projectManagement.meeting.peopleSaveHint') }}</p>
                <div class="d-flex flex-wrap ga-3 align-end">
                  <div class="flex-grow-1" style="min-width: 240px">
                    <MngDirectoryPickerField
                      v-model="pendingInternalIds"
                      entity="user"
                      multiple
                      :external-picker="internalPicker"
                      :label="t('projectManagement.meeting.internalPeople')"
                      :placeholder="t('projectManagement.meeting.internalPeopleHint')"
                    />
                  </div>
                  <v-btn
                    variant="tonal"
                    :disabled="pendingInternalIds.length === 0"
                    @click="addPendingInternal"
                  >
                    {{ t('projectManagement.meeting.addToList') }}
                  </v-btn>
                </div>
                <div class="d-flex flex-wrap ga-3 align-end">
                  <v-autocomplete
                    v-model="pendingExternalIds"
                    class="flex-grow-1"
                    style="min-width: 240px"
                    :items="externalPickerItems"
                    item-title="name"
                    item-value="id"
                    multiple
                    chips
                    closable-chips
                    :label="t('projectManagement.meeting.externalPeople')"
                    :hint="t('projectManagement.meeting.externalPeopleHint')"
                    :no-data-text="t('projectManagement.meeting.externalPeopleEmpty')"
                    persistent-hint
                    density="comfortable"
                  />
                  <v-btn
                    variant="tonal"
                    :disabled="pendingExternalIds.length === 0"
                    @click="addPendingExternal"
                  >
                    {{ t('projectManagement.meeting.addToList') }}
                  </v-btn>
                </div>
                <v-table v-if="draftAttendance.length" density="compact" class="pm-people-table">
                  <thead>
                    <tr>
                      <th>{{ t('projectManagement.meeting.columnPerson') }}</th>
                      <th>{{ t('projectManagement.meeting.columnKind') }}</th>
                      <th>{{ t('projectManagement.meeting.columnOrganization') }}</th>
                      <th>{{ t('projectManagement.meeting.columnPresence') }}</th>
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="row in draftAttendance" :key="row.id">
                      <td>{{ row.displayName }}</td>
                      <td>{{ row.kind === 'external' ? t('projectManagement.meeting.externalPeople') : t('projectManagement.meeting.internalPeople') }}</td>
                      <td>{{ row.organization || '—' }}</td>
                      <td class="pm-people-presence">
                        <v-select
                          :model-value="presenceOf(row)"
                          :items="presenceItems"
                          item-title="title"
                          item-value="value"
                          density="compact"
                          variant="outlined"
                          hide-details
                          @update:model-value="setPresence(row, String($event || ''))"
                        />
                      </td>
                      <td class="text-right">
                        <v-btn icon size="small" variant="text" color="error" @click="dropDraftRow(row)">
                          <TrashIcon size="16" />
                        </v-btn>
                      </td>
                    </tr>
                  </tbody>
                </v-table>
                <p v-else class="text-caption text-medium-emphasis mb-0">{{ t('projectManagement.meeting.peopleEmpty') }}</p>
                <p v-if="meetingForm.attendees" class="text-caption text-medium-emphasis mb-0">
                  {{ t('projectManagement.meeting.legacyAttendees') }}: {{ meetingForm.attendees }}
                </p>
              </div>
            </v-window-item>

            <v-window-item value="agenda">
              <div class="pt-2">
                <PmMeetingDocField
                  :source="agendaDoc.source"
                  :body="agendaDoc.body"
                  :resource-id="agendaDoc.resourceId"
                  :resource-name="agendaDoc.resourceName"
                  :loading="agendaDoc.loading"
                  :write-hint="t('projectManagement.meeting.writeAgendaHint')"
                  :empty-label="t('projectManagement.meeting.noAgenda')"
                  @update:source="agendaDoc.source = $event"
                  @update:body="agendaDoc.body = $event"
                  @pick="openPick('agenda')"
                  @clear="clearMeetingDoc('agenda')"
                />
              </div>
            </v-window-item>

            <v-window-item value="minutes">
              <div class="pt-2">
                <p class="text-caption text-medium-emphasis mb-2">{{ t('projectManagement.meeting.minutesHint') }}</p>
                <PmMeetingDocField
                  :source="minutesDoc.source"
                  :body="minutesDoc.body"
                  :resource-id="minutesDoc.resourceId"
                  :resource-name="minutesDoc.resourceName"
                  :loading="minutesDoc.loading"
                  :write-hint="t('projectManagement.meeting.writeMinutesHint')"
                  :empty-label="t('projectManagement.meeting.noMinutes')"
                  @update:source="minutesDoc.source = $event"
                  @update:body="minutesDoc.body = $event"
                  @pick="openPick('minutes')"
                  @clear="clearMeetingDoc('minutes')"
                />
              </div>
            </v-window-item>

            <v-window-item value="actions">
              <div class="pt-2">
                <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-2">
                  <div class="text-subtitle-2">{{ t('projectManagement.meeting.dialog.sectionActions') }}</div>
                  <v-btn
                    size="small"
                    color="primary"
                    variant="tonal"
                    :disabled="meetingForm.status === 'cancelled'"
                    @click="addActionFromDialog"
                  >
                    <PlusIcon size="16" class="mr-1" />
                    {{ t('projectManagement.meeting.newAction') }}
                  </v-btn>
                </div>
                <p v-if="meetingForm.status === 'cancelled'" class="text-caption text-medium-emphasis mb-2">
                  {{ t('projectManagement.meeting.noActionWhenCancelled') }}
                </p>
                <v-table :key="visibleActions.map((row) => row.id).join('|')" density="comfortable" class="rounded-lg border">
                  <thead>
                    <tr>
                      <th>{{ t('projectManagement.meeting.action') }}</th>
                      <th>{{ t('projectManagement.fields.status') }}</th>
                      <th>{{ t('projectManagement.meeting.owner') }}</th>
                      <th>{{ t('projectManagement.meeting.dueDate') }}</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="action in visibleActions" :key="action.id">
                      <td>
                        <div>{{ action.title }}</div>
                        <div v-if="action.code" class="text-caption text-medium-emphasis">{{ action.code }}</div>
                      </td>
                      <td>
                        <v-chip size="small" :color="actionStatusColor(action)" variant="tonal">
                          {{ actionStatusLabel(action.status) }}
                        </v-chip>
                      </td>
                      <td>{{ action.ownerName || '—' }}</td>
                      <td>{{ formatPmDateOrDash(action.dueDate) }}</td>
                      <td class="text-right">
                        <v-btn
                          v-if="action.open"
                          size="small"
                          variant="text"
                          color="success"
                          :loading="closingId === action.id"
                          @click="markDone(action)"
                        >
                          {{ t('projectManagement.meeting.markDone') }}
                        </v-btn>
                        <v-btn size="small" variant="text" @click="openEditAction(action)">{{ t('projectManagement.edit') }}</v-btn>
                        <v-btn icon size="small" variant="text" color="error" @click="deleteActionTarget = action">
                          <TrashIcon size="16" />
                        </v-btn>
                      </td>
                    </tr>
                    <tr v-if="!visibleActions.length">
                      <td colspan="5" class="text-center text-medium-emphasis py-4">
                        {{ t('projectManagement.meeting.emptyActions') }}
                      </td>
                    </tr>
                  </tbody>
                </v-table>
              </div>
            </v-window-item>
          </v-window>
          </div>
        </v-card-text>
        <v-card-actions>
          <v-btn
            v-if="editingMeeting"
            icon
            variant="text"
            color="error"
            @click="askDeleteEditing"
          >
            <TrashIcon size="18" />
          </v-btn>
          <v-btn
            v-if="editingMeeting && meetingForm.status !== 'cancelled'"
            variant="text"
            color="warning"
            :loading="statusBusyId === editingMeeting.id"
            @click="askCancelEditing"
          >
            {{ t('projectManagement.meeting.cancelOccurrence') }}
          </v-btn>
          <v-btn
            v-if="editingMeeting && meetingForm.status === 'scheduled'"
            variant="text"
            color="success"
            :loading="statusBusyId === editingMeeting.id"
            @click="markEditingHeld"
          >
            {{ t('projectManagement.meeting.markHeld') }}
          </v-btn>
          <v-spacer />
          <v-btn variant="text" @click="meetingDialog = false">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="primary" :loading="saving" :disabled="!canSaveMeeting" @click="saveMeeting">
            {{ t('projectManagement.save') }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="seriesDialog" max-width="640">
      <v-card rounded="lg">
        <v-card-title>
          {{ editingSeriesId ? t('projectManagement.meeting.editSeries') : t('projectManagement.meeting.newSeries') }}
        </v-card-title>
        <v-card-subtitle class="pb-0">
          {{
            editingSeriesId
              ? t('projectManagement.meeting.dialog.subtitleSeriesEdit')
              : t('projectManagement.meeting.dialog.subtitleSeriesNew')
          }}
        </v-card-subtitle>
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="seriesForm.name" :label="t('projectManagement.fields.name')" density="comfortable" />
          <v-select v-model="seriesForm.wbsId" :items="wbsItems" :label="t('projectManagement.fields.wbsCode')" density="comfortable" />
          <v-text-field
            v-if="!editingSeriesId"
            v-model="seriesForm.firstStart"
            type="datetime-local"
            :label="t('projectManagement.meeting.firstStart')"
            density="comfortable"
          />
          <v-select
            v-if="editingSeriesId"
            v-model="seriesForm.weekday"
            :items="weekdayItems"
            :label="t('projectManagement.meeting.weekday')"
            density="comfortable"
          />
          <div v-else class="text-body-2">
            {{ t('projectManagement.meeting.weekday') }}:
            {{ weekdayLabel(derivedWeekday || seriesForm.weekday) }}
          </div>
          <div class="d-flex flex-wrap ga-3">
            <v-text-field
              v-if="editingSeriesId"
              v-model="seriesForm.startTime"
              type="time"
              :label="t('projectManagement.meeting.startTime')"
              density="comfortable"
              class="flex-grow-1"
            />
            <v-text-field
              v-model.number="seriesForm.durationMinutes"
              type="number"
              min="15"
              max="480"
              step="15"
              :label="t('projectManagement.meeting.duration')"
              density="comfortable"
              class="flex-grow-1"
            />
          </div>
          <v-text-field
            v-model="seriesForm.until"
            type="date"
            :label="t('projectManagement.meeting.seriesUntil')"
            density="comfortable"
          />
          <p class="text-caption text-medium-emphasis mb-0">{{ t('projectManagement.meeting.horizonHint') }}</p>
          <v-text-field v-model="seriesForm.location" :label="t('projectManagement.meeting.location')" density="comfortable" />
          <v-text-field v-model="seriesForm.meetingUrl" :label="t('projectManagement.meeting.meetingUrl')" density="comfortable" />
          <v-textarea v-model="seriesForm.agenda" :label="t('projectManagement.meeting.agenda')" density="comfortable" rows="2" auto-grow />
          <p class="text-caption text-medium-emphasis mb-0">{{ t('projectManagement.meeting.seriesPeopleHint') }}</p>
          <v-textarea v-model="seriesForm.note" :label="t('projectManagement.meeting.note')" density="comfortable" rows="2" auto-grow />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="seriesDialog = false">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="primary" :loading="saving" :disabled="!canSaveSeries" @click="saveSeries">
            {{ t('projectManagement.save') }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="actionDialog" max-width="720">
      <v-card rounded="lg">
        <v-card-title>
          {{ editingActionId ? t('projectManagement.meeting.editAction') : t('projectManagement.meeting.newAction') }}
        </v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <div class="d-flex flex-wrap ga-3">
            <v-text-field
              v-model="actionForm.code"
              :label="t('projectManagement.meeting.actionCode')"
              maxlength="32"
              density="comfortable"
              style="max-width: 140px"
            />
            <v-text-field
              v-model="actionForm.title"
              :label="t('projectManagement.meeting.action')"
              density="comfortable"
              class="flex-grow-1"
            />
          </div>
          <p class="text-caption text-medium-emphasis mb-0">{{ t('projectManagement.meeting.ownerHint') }}</p>
          <MngDirectoryPickerField
            v-model="actionForm.userIds"
            entity="user"
            multiple
            :external-picker="actionUserPicker"
            :label="t('projectManagement.meeting.targetUsers')"
          />
          <v-autocomplete
            v-model="actionForm.personIds"
            :items="externalTargetItems"
            item-title="name"
            item-value="id"
            :label="t('projectManagement.meeting.targetPeople')"
            multiple
            chips
            closable-chips
            clearable
            density="comfortable"
          />
          <v-combobox
            v-model="actionForm.organizations"
            :items="firmOptions"
            :label="t('projectManagement.meeting.targetFirms')"
            :hint="t('projectManagement.meeting.targetFirmsHint')"
            persistent-hint
            multiple
            chips
            closable-chips
            clearable
            density="comfortable"
          />
          <v-select v-model="actionForm.wbsId" :items="wbsItems" :label="t('projectManagement.fields.wbsCode')" density="comfortable" />
          <v-select v-model="actionForm.status" :items="actionStatusItems" :label="t('projectManagement.fields.status')" density="comfortable" />
          <v-text-field v-model="actionForm.dueDate" type="date" :label="t('projectManagement.meeting.dueDate')" density="comfortable" />
          <v-textarea v-model="actionForm.note" :label="t('projectManagement.meeting.actionNote')" density="comfortable" rows="2" auto-grow />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="actionDialog = false">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="primary" :loading="saving" :disabled="!canSaveAction" @click="saveAction">
            {{ t('projectManagement.save') }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog :model-value="Boolean(deleteMeetingTarget)" max-width="440" @update:model-value="onDeleteMeetingDialog">
      <v-card rounded="lg">
        <v-card-title>{{ t('projectManagement.meeting.deleteTitle') }}</v-card-title>
        <v-card-text>{{ t('projectManagement.meeting.deleteConfirm') }}</v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="deleteMeetingTarget = null">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="error" :loading="deleting" @click="executeDeleteMeeting">{{ t('projectManagement.delete') }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog :model-value="Boolean(deleteSeriesTarget)" max-width="440" @update:model-value="onDeleteSeriesDialog">
      <v-card rounded="lg">
        <v-card-title>{{ t('projectManagement.meeting.deleteSeriesTitle') }}</v-card-title>
        <v-card-text>{{ t('projectManagement.meeting.deleteSeriesConfirm') }}</v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="deleteSeriesTarget = null">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="error" :loading="deleting" @click="executeDeleteSeries">{{ t('projectManagement.delete') }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog :model-value="Boolean(cancelTarget)" max-width="440" @update:model-value="onCancelDialog">
      <v-card rounded="lg">
        <v-card-title>{{ t('projectManagement.meeting.cancelTitle') }}</v-card-title>
        <v-card-text>
          <p class="mb-3">{{ t('projectManagement.meeting.cancelConfirm') }}</p>
          <v-textarea
            v-model="cancelReasonDraft"
            :label="t('projectManagement.meeting.cancelReason')"
            :hint="t('projectManagement.meeting.cancelReasonHint')"
            persistent-hint
            density="comfortable"
            rows="2"
            auto-grow
          />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="cancelTarget = null">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="warning" :loading="Boolean(statusBusyId)" @click="executeCancelOccurrence">
            {{ t('projectManagement.meeting.cancelOccurrence') }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog :model-value="Boolean(deleteActionTarget)" max-width="440" @update:model-value="onDeleteActionDialog">
      <v-card rounded="lg">
        <v-card-title>{{ t('projectManagement.meeting.deleteActionTitle') }}</v-card-title>
        <v-card-text>{{ t('projectManagement.meeting.deleteActionConfirm') }}</v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="deleteActionTarget = null">{{ t('projectManagement.cancel') }}</v-btn>
          <v-btn color="error" :loading="deleting" @click="executeDeleteAction">{{ t('projectManagement.delete') }}</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <PmPickDocumentDialog
      v-model="pickOpen"
      :project-id="projectId"
      :project-code="projectCode"
      :hub-folder-id="hubFolderId"
      markdown-only
      @pick="pickDocument"
      @hub-ready="emit('hubReady', $event)"
    />
  </div>
</template>

<style scoped>
.pm-calendar {
  background: rgb(var(--v-theme-surface));
  padding: 12px;
}
.pm-calendar :deep(.pm-cal-cancelled) {
  opacity: 0.55;
  text-decoration: line-through;
}
.pm-calendar :deep(.fc-event) {
  cursor: pointer;
}
.pm-meeting-dialog :deep(.v-window),
.pm-meeting-dialog :deep(.v-window__container),
.pm-meeting-dialog :deep(.v-window-item) {
  overflow: visible;
  height: auto;
}
.pm-people-presence {
  min-width: 180px;
  width: 200px;
}
</style>
