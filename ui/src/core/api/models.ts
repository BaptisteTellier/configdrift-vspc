/** The models of WebUi/spec/swagger.json. A test compares the two. */

export type ChangeCategory = 'Job' | 'Server' | 'Restore';

export type ChangeAction = 'Added' | 'Removed' | 'Changed' | 'Restored';

export type FieldOperation = 'Changed' | 'Added' | 'Removed';

export type ScanState = 'Queued' | 'Running' | 'Completed' | 'Failed';

export type ExportFormat = 'Csv' | 'Html';

export interface PluginAbout {
    version: string;
}

export interface OperationResult {
    succeeded: boolean;
    message: string;
}

export interface PagingInfo {
    total: number;
    offset: number;
    limit: number;
}

export interface DashboardRequest {
    days: number;
    lastDay?: string;
    companyUid?: string;
    serverUid?: string;
    categories?: ChangeCategory[];
    onlyRisky?: boolean;
    onlyUnreviewed?: boolean;
    onlyWithChanges?: boolean;
    offset?: number;
    limit?: number;
}

export interface DashboardCell {
    day: string;
    jobs: number;
    servers: number;
    restores: number;
    risky: number;
    unreviewed: number;
    scans: number;
    failedScans: number;
    riskyUnreviewed: number;
    jobsUnreviewed: number;
    serversUnreviewed: number;
}

/** All servers of the filter together. */
export interface DashboardDay {
    day: string;
    jobs: number;
    servers: number;
    restores: number;
    risky: number;
    riskyUnreviewed: number;
}

/** A server and a day with risky changes that nobody has reviewed. */
export interface DashboardAttention {
    serverUid: string;
    serverName: string;
    companyName: string;
    day: string;
    count: number;
}

/** Days on which no scan of a server worked, or on which there was none. */
export interface DashboardGap {
    serverUid: string;
    serverName: string;
    failed: boolean;
    days: number;
    lastDay: string;
}

export interface DashboardRow {
    serverUid: string;
    serverName: string;
    companyName: string;
    cells: DashboardCell[];
}

export interface DashboardTotals {
    jobs: number;
    servers: number;
    restores: number;
    risky: number;
    unreviewed: number;
    riskyUnreviewed: number;
}

export interface Dashboard {
    days: string[];
    today: string;
    rows: DashboardRow[];
    totals: DashboardTotals;
    paging: PagingInfo;
    timeZone: string;
    perDay: DashboardDay[];
    attention: DashboardAttention[];
    attentionDays: number;
    attentionServers: number;
    gaps: DashboardGap[];
    gapServers: number;
}

export interface ChangeFilter {
    search?: string;
    companyUid?: string;
    serverUid?: string;
    categories?: ChangeCategory[];
    onlyRisky?: boolean;
    onlyUnreviewed?: boolean;
    fromDay?: string;
    toDay?: string;
}

export interface ChangePageRequest {
    filter: ChangeFilter;
    offset?: number;
    limit?: number;
}

export interface FieldChange {
    label: string;
    operation: FieldOperation;
    before?: string;
    after?: string;
}

export interface Change {
    id: string;
    serverUid: string;
    serverName: string;
    companyName: string;
    occurredAt: string;
    notBefore?: string;
    category: ChangeCategory;
    action: ChangeAction;
    kind: string;
    objectName: string;
    risky: boolean;
    reasons: string[];
    fields: FieldChange[];
    fieldCount: number;
    initiatedBy?: string;
    result?: string;
    reviewedAt?: string;
    reviewedBy?: string;
    reviewComment?: string;
}

export interface ChangePage {
    items: Change[];
    paging: PagingInfo;
}

export interface ReviewRequest {
    ids: string[];
    reviewed: boolean;
    comment?: string;
}

export interface ExportRequest {
    filter: ChangeFilter;
    format: ExportFormat;
}

export interface ExportFile {
    fileName: string;
    contentType: string;
    content: string;
}

export interface DriftServer {
    uid: string;
    name: string;
    companyUid: string;
    companyName: string;
    version: string;
    scanned: boolean;
    lastScanAt?: string;
    lastState?: ScanState;
    lastError?: string;
    lastNotes?: string[];
    firstScanAt?: string;
    nextScanAt?: string;
}

export interface DriftServerList {
    items: DriftServer[];
}

export interface ServerSelectionRequest {
    serverUids: string[];
    scanned: boolean;
}

export interface ScanRequest {
    serverUids?: string[];
    allServers?: boolean;
}

export interface CompareRequest {
    serverUid: string;
    fromDay: string;
    toDay: string;
}

export interface CompareItem {
    category: ChangeCategory;
    action: ChangeAction;
    kind: string;
    objectName: string;
    risky: boolean;
    reasons: string[];
    fields: FieldChange[];
    fieldCount: number;
}

export interface Comparison {
    items: CompareItem[];
    unchanged: number;
    notes: string[];
}

export interface PluginSettings {
    scheduleEnabled: boolean;
    intervalHours: number;
    keepDays: number;
    raiseAlarms: boolean;
}

export interface PortalMenu {
    dashboard: boolean;
    changes: boolean;
    compare: boolean;
    servers: boolean;
}
