/** The `data-selector-id` of the parts of a page that a UI test looks for. It never carries a translated text. */
export const dataSelectors = {
    start: { menu: 'configdrift-start-menu' },
    dashboard: { recap: 'configdrift-dashboard-recap', timeline: 'configdrift-dashboard-timeline', day: 'configdrift-dashboard-day', cell: 'configdrift-dashboard-cell' },
    changes: { card: 'configdrift-change-card', grid: 'configdrift-changes-grid' },
    compare: { result: 'configdrift-compare-result' },
    servers: { table: 'configdrift-servers-table' },
} as const;
