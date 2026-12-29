import {
    BranchCompare,
    BranchCompareFilled,
    FlagCheckered,
    FlagCheckeredFilled,
    Home,
    HomeFilled,
    ListTextBulletClock,
    ListTextBulletClockFilled,
    Settings,
    SettingsFilled,
} from '@veeam/icons';
import { RouteLevels } from '@veeam-vspc/shared/vspc/stores';

import type { VspcAppRouteItem } from '@veeam-vspc/shared/components';

import type { PluginLang } from '#/configs/languages';

import { PortalPaths, RouteIds, RoutePaths } from '#/configs/enums';
import { PortalPage } from '#/views/components';
import { ChangesPage } from '#/views/pages/ChangesPage';
import { ComparePage } from '#/views/pages/ComparePage';
import { DashboardPage } from '#/views/pages/DashboardPage';
import { GettingStartedPage } from '#/views/pages/GettingStartedPage';
import { ServersPage } from '#/views/pages/ServersPage';

export const allRoutes: Record<RouteIds, VspcAppRouteItem> = {
    [RouteIds.GettingStarted]: {
        path: RoutePaths.GettingStarted,
        exact: true,
        index: true,
        component: GettingStartedPage,
        navIcon: ({ active }) => (active ? <FlagCheckeredFilled /> : <FlagCheckered />),
        level: RouteLevels.NavMenuItem,
        navNameKey: 'GETTING_STARTED' as PluginLang['GETTING_STARTED'],
    },
    [RouteIds.Dashboard]: {
        path: RoutePaths.Dashboard,
        exact: true,
        component: DashboardPage,
        navIcon: ({ active }) => (active ? <HomeFilled /> : <Home />),
        level: RouteLevels.NavMenuItem,
        navNameKey: 'DASHBOARD' as PluginLang['DASHBOARD'],
    },
    [RouteIds.Changes]: {
        path: RoutePaths.Changes,
        exact: true,
        component: ChangesPage,
        navIcon: ({ active }) => (active ? <ListTextBulletClockFilled /> : <ListTextBulletClock />),
        level: RouteLevels.NavMenuItem,
        navNameKey: 'CHANGES' as PluginLang['CHANGES'],
    },
    [RouteIds.Compare]: {
        path: RoutePaths.Compare,
        exact: true,
        component: ComparePage,
        navIcon: ({ active }) => (active ? <BranchCompareFilled /> : <BranchCompare />),
        level: RouteLevels.NavMenuItem,
        navNameKey: 'COMPARE' as PluginLang['COMPARE'],
    },
    [RouteIds.Servers]: {
        path: RoutePaths.Servers,
        exact: true,
        component: ServersPage,
        navIcon: ({ active }) => (active ? <SettingsFilled /> : <Settings />),
        level: RouteLevels.NavMenuItem,
        navNameKey: 'SERVERS_AND_SCHEDULE' as PluginLang['SERVERS_AND_SCHEDULE'],
    },
};

/** The pages in the window of the plugin, in the order of its menu. */
export const pluginRoutes: VspcAppRouteItem[] = [
    allRoutes[RouteIds.GettingStarted],
    allRoutes[RouteIds.Dashboard],
    allRoutes[RouteIds.Changes],
    allRoutes[RouteIds.Compare],
    allRoutes[RouteIds.Servers],
];

const DashboardPortalPage = () => (
    <PortalPage titleKey='DASHBOARD'>
        <DashboardPage />
    </PortalPage>
);

const ChangesPortalPage = () => (
    <PortalPage titleKey='CHANGES'>
        <ChangesPage />
    </PortalPage>
);

const ComparePortalPage = () => (
    <PortalPage titleKey='COMPARE'>
        <ComparePage />
    </PortalPage>
);

const ServersPortalPage = () => (
    <PortalPage titleKey='SERVERS_AND_SCHEDULE'>
        <ServersPage />
    </PortalPage>
);

/** The pages that the portal shows in a frame. They stand beside the layout, because the portal draws the menu around them. */
export const portalRoutes: VspcAppRouteItem[] = [
    { path: PortalPaths.Dashboard, exact: true, component: DashboardPortalPage },
    { path: PortalPaths.Changes, exact: true, component: ChangesPortalPage },
    { path: PortalPaths.Compare, exact: true, component: ComparePortalPage },
    { path: PortalPaths.Servers, exact: true, component: ServersPortalPage },
];
