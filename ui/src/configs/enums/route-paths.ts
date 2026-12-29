/** The path of each page in the window of the plugin. */
export const RoutePaths = {
    GettingStarted: '',
    Dashboard: 'dashboard',
    Changes: 'changes',
    Compare: 'compare',
    Servers: 'servers',
} as const;

/**
 * The same pages in a frame of the portal's Home menu. Each path is the `pagePath` of a layout file in layout-config,
 * and has to be unique among all plugins.
 */
export const PortalPaths = {
    Dashboard: 'configDriftDashboard',
    Changes: 'configDriftChanges',
    Compare: 'configDriftCompare',
    Servers: 'configDriftServers',
} as const;

export const isPortalPath = (pathname: string): boolean => Object.values<string>(PortalPaths).includes(pathname.replace(/^\/|\/$/g, ''));

/** The address of a page, of the same kind as the one that is open: a page in a frame must not open the window in it. */
export const pageAddress = (page: keyof typeof PortalPaths, currentPathname: string): string =>
    `/${isPortalPath(currentPathname) ? PortalPaths[page] : RoutePaths[page]}`;
