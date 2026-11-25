import { defineStore } from 'pinia';
import {
  ocBuildColumnQueryRequest,
  ocExecuteQuery,
  ocGetBoardContext,
  ocGetBoardListPage,
  ocListBoardsForWorkspace,
  ocListVisibleWorkspaces,
  ocOperationsLive,
} from '@/services/operationCoreService';
import { ocListWorkspaceFolders } from '@/services/operationCore/workspaceFolders';
import type {
  OcBoardColumn,
  OcBoardListRequest,
  OcBoardRuntimeContext,
  OcColumnItemsState,
  OcPersonDisplay,
  OcWorkItemCard,
  OpBoard,
  OpWorkspace,
  OpWorkspaceFolder,
} from '@/types/apps/operationCore';

const emptyColumnState = (): OcColumnItemsState => ({ items: [], total: 0, error: null });

export const useOperationCoreStore = defineStore('operationCore', {
  state: () => ({
    workspaces: [] as OpWorkspace[],
    folders: [] as OpWorkspaceFolder[],
    boardsByWorkspace: {} as Record<string, OpBoard[]>,
    loadingWorkspaces: false,
    loadingBoards: {} as Record<string, boolean>,
    error: null as string | null,
    operationsLive: null as boolean | null,
    workspacesLoadedAt: 0 as number,

    activeBoardId: null as string | null,
    boardContext: null as OcBoardRuntimeContext | null,
    columnItems: {} as Record<string, OcColumnItemsState>,
    columnLoading: {} as Record<string, boolean>,
    columnLoadingMore: {} as Record<string, boolean>,
    boardPeople: {} as Record<string, OcPersonDisplay>,
    boardGroups: {} as Record<string, OcPersonDisplay>,
    loadingBoardContext: false,
    boardError: null as string | null,

    // Liste görünümü (server-side sayfalama/sıralama/filtre/arama)
    listItems: [] as OcWorkItemCard[],
    listTotal: 0,
    listHierarchy: false,
    listLoading: false,
    listError: null as string | null,
    /** all, backlog veya sprint kimliği. Liste ve kanban aynı süzgeci kullanır. */
    boardSprintScope: 'all' as string,
    /** Board geçişinde geciken API yanıtlarının state'e yazılmasını engeller. */
    boardDataEpoch: 0,
  }),

  getters: {
    boardsForWorkspace: (state) => (workspaceId: string) => state.boardsByWorkspace[workspaceId] ?? [],

    isListPreferred: (state) => (state.boardContext?.viewType ?? 'list') !== 'kanban',

    allBoardItems(state): { item: OcColumnItemsState['items'][number]; columnTitle: string }[] {
      if (!state.boardContext) return [];
      const seen = new Set<string>();
      const out: { item: OcColumnItemsState['items'][number]; columnTitle: string }[] = [];
      for (const col of state.boardContext.columns) {
        const bucket = state.columnItems[col.stateId];
        for (const item of bucket?.items ?? []) {
          if (seen.has(item.id)) continue;
          seen.add(item.id);
          out.push({ item, columnTitle: col.title || col.stateId });
        }
      }
      return out;
    },
  },

  actions: {
    async loadWorkspaces(force = false) {
      const ttlMs = 60_000;
      if (
        !force &&
        this.workspaces.length > 0 &&
        this.workspacesLoadedAt > 0 &&
        Date.now() - this.workspacesLoadedAt < ttlMs
      ) {
        return;
      }

      this.loadingWorkspaces = true;
      this.error = null;
      try {
        this.workspaces = await ocListVisibleWorkspaces();
        this.workspacesLoadedAt = Date.now();
      } catch (e: unknown) {
        this.error = e instanceof Error ? e.message : String(e);
        this.workspaces = [];
        this.workspacesLoadedAt = 0;
      } finally {
        this.loadingWorkspaces = false;
      }
    },

    async loadFolders() {
      try {
        this.folders = await ocListWorkspaceFolders();
      } catch {
        this.folders = [];
      }
    },

    async loadBoardsForWorkspace(workspaceId: string, force = false) {
      if (!workspaceId) return;
      if (!force && this.boardsByWorkspace[workspaceId]) return;

      this.loadingBoards = { ...this.loadingBoards, [workspaceId]: true };
      this.error = null;
      try {
        const boards = await ocListBoardsForWorkspace(workspaceId);
        this.boardsByWorkspace = { ...this.boardsByWorkspace, [workspaceId]: boards };
      } catch (e: unknown) {
        this.error = e instanceof Error ? e.message : String(e);
        this.boardsByWorkspace = { ...this.boardsByWorkspace, [workspaceId]: [] };
      } finally {
        this.loadingBoards = { ...this.loadingBoards, [workspaceId]: false };
      }
    },

    /** Yalnızca açıkça genişletme/tümünü-aç gibi kullanıcı aksiyonlarında — sayfa açılışında çağırma. */
    async loadAllBoards() {
      await Promise.all(this.workspaces.map((w) => this.loadBoardsForWorkspace(w.__dataId, true)));
    },

    async pingOperations() {
      try {
        await ocOperationsLive();
        this.operationsLive = true;
      } catch {
        this.operationsLive = false;
      }
    },

    clearBoardState() {
      this.boardDataEpoch += 1;
      this.activeBoardId = null;
      this.boardContext = null;
      this.columnItems = {};
      this.columnLoading = {};
      this.columnLoadingMore = {};
      this.boardPeople = {};
      this.boardGroups = {};
      this.boardError = null;
      this.listItems = [];
      this.listTotal = 0;
      this.listError = null;
      this.boardSprintScope = 'all';
    },

    async loadBoard(boardId: string, force = false) {
      if (!boardId) return;
      if (!force && this.activeBoardId === boardId && this.boardContext) {
        return;
      }

      const switchingBoard = this.boardContext?.boardId !== boardId;
      const requestBoardId = boardId;
      const epoch = ++this.boardDataEpoch;
      this.activeBoardId = requestBoardId;
      this.loadingBoardContext = true;
      this.boardError = null;

      // Board değişiminde eski board verisini hemen kaldır (yanlış board flash'ını önler).
      if (switchingBoard) {
        this.boardContext = null;
        this.boardSprintScope = 'all';
      }

      this.columnItems = {};
      this.columnLoading = {};
      this.columnLoadingMore = {};
      this.boardPeople = {};
      this.boardGroups = {};

      this.listItems = [];
      this.listTotal = 0;
      this.listError = null;

      try {
        const ctx = await ocGetBoardContext(requestBoardId);
        if (this.boardDataEpoch !== epoch || this.activeBoardId !== requestBoardId) return;
        this.boardContext = ctx;
        // Liste görünümü server-side sayfalama kullanır (kolonları toplu yüklemez); kanban kolon sorgularıyla çalışır.
        const isList = (ctx.viewType ?? 'list') !== 'kanban';
        if (!isList) {
          await this.loadAllColumns(ctx.columns, epoch, requestBoardId);
        }
      } catch (e: unknown) {
        if (this.boardDataEpoch !== epoch || this.activeBoardId !== requestBoardId) return;
        this.boardContext = null;
        this.boardError = e instanceof Error ? e.message : String(e);
      } finally {
        if (this.boardDataEpoch === epoch && this.activeBoardId === requestBoardId) {
          this.loadingBoardContext = false;
        }
      }
    },

    columnQuery(column: OcBoardColumn) {
      const request = ocBuildColumnQueryRequest(column);
      const scope = this.boardSprintScope?.trim();
      if (!scope || scope === 'all') return request;
      return {
        ...request,
        parameters: { ...request.parameters, sprintScope: scope },
      };
    },

    async loadBoardListPage(request: OcBoardListRequest, expectedBoardId?: string) {
      const targetBoardId = (expectedBoardId ?? this.activeBoardId)?.trim();
      if (!targetBoardId) return;
      const epoch = this.boardDataEpoch;
      this.listLoading = true;
      this.listError = null;
      try {
        const res = await ocGetBoardListPage(targetBoardId, request);
        if (this.boardDataEpoch !== epoch || this.activeBoardId !== targetBoardId) return;
        this.listItems = res.items;
        this.listTotal = res.total;
        this.listHierarchy = res.hierarchy === true;
        if (res.people && Object.keys(res.people).length > 0) {
          this.boardPeople = { ...this.boardPeople, ...res.people };
        }
        if (res.groups && Object.keys(res.groups).length > 0) {
          this.boardGroups = { ...this.boardGroups, ...res.groups };
        }
      } catch (e: unknown) {
        if (this.boardDataEpoch !== epoch || this.activeBoardId !== targetBoardId) return;
        this.listItems = [];
        this.listTotal = 0;
        this.listHierarchy = false;
        this.listError = e instanceof Error ? e.message : String(e);
      } finally {
        if (this.boardDataEpoch === epoch && this.activeBoardId === targetBoardId) {
          this.listLoading = false;
        }
      }
    },

    async loadColumn(column: OcBoardColumn, epoch?: number, expectedBoardId?: string) {
      const boardId = expectedBoardId ?? this.activeBoardId;
      const generation = epoch ?? this.boardDataEpoch;
      if (!boardId) return;

      const stateId = column.stateId;
      this.columnLoading = { ...this.columnLoading, [stateId]: true };
      this.columnItems = {
        ...this.columnItems,
        [stateId]: { ...emptyColumnState(), error: null },
      };

      try {
        const res = await ocExecuteQuery(column.queryKey, this.columnQuery(column));
        if (this.boardDataEpoch !== generation || this.activeBoardId !== boardId) return;
        this.columnItems = {
          ...this.columnItems,
          [stateId]: { items: res.items, total: res.total, error: null },
        };
        if (res.people && Object.keys(res.people).length > 0) {
          this.boardPeople = { ...this.boardPeople, ...res.people };
        }
        if (res.groups && Object.keys(res.groups).length > 0) {
          this.boardGroups = { ...this.boardGroups, ...res.groups };
        }
      } catch (e: unknown) {
        if (this.boardDataEpoch !== generation || this.activeBoardId !== boardId) return;
        this.columnItems = {
          ...this.columnItems,
          [stateId]: {
            items: [],
            total: 0,
            error: e instanceof Error ? e.message : String(e),
          },
        };
      } finally {
        if (this.boardDataEpoch === generation && this.activeBoardId === boardId) {
          this.columnLoading = { ...this.columnLoading, [stateId]: false };
        }
      }
    },

    /** Kanban kolonunda sonraki sayfayı yükleyip mevcut kartlara ekler (skip = yüklenmiş kart sayısı). */
    async loadMoreColumn(column: OcBoardColumn) {
      const stateId = column.stateId;
      const bucket = this.columnItems[stateId];
      if (!bucket || this.columnLoadingMore[stateId]) return;
      if (bucket.items.length >= bucket.total) return;

      this.columnLoadingMore = { ...this.columnLoadingMore, [stateId]: true };
      try {
        const base = this.columnQuery(column);
        const res = await ocExecuteQuery(column.queryKey, { ...base, skip: bucket.items.length });

        const existing = new Set(bucket.items.map((i) => i.id));
        const appended = res.items.filter((i) => !existing.has(i.id));
        this.columnItems = {
          ...this.columnItems,
          [stateId]: { items: [...bucket.items, ...appended], total: res.total, error: null },
        };
        if (res.people && Object.keys(res.people).length > 0) {
          this.boardPeople = { ...this.boardPeople, ...res.people };
        }
        if (res.groups && Object.keys(res.groups).length > 0) {
          this.boardGroups = { ...this.boardGroups, ...res.groups };
        }
      } catch {
        // Sonraki sayfa hatası mevcut kartları silmez; kullanıcı yeniden deneyebilir.
      } finally {
        this.columnLoadingMore = { ...this.columnLoadingMore, [stateId]: false };
      }
    },

    async loadAllColumns(columns: OcBoardColumn[], epoch?: number, expectedBoardId?: string) {
      const concurrency = 4;
      for (let i = 0; i < columns.length; i += concurrency) {
        const batch = columns.slice(i, i + concurrency);
        await Promise.all(batch.map((col) => this.loadColumn(col, epoch, expectedBoardId)));
      }
    },

    async refreshBoard() {
      if (!this.activeBoardId) return;
      await this.loadBoard(this.activeBoardId, true);
    },

    clearError() {
      this.error = null;
    },

    clearBoardError() {
      this.boardError = null;
    },
  },
});
