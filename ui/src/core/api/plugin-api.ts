/**
 * Copyright © Veeam Software Group GmbH.
 */

// NOTICE: This file contains code generated or modified with AI assistance.

import { appMountPath } from '@veeam-vspc/shared/vspc/helpers';

import type { TransportRequestOptions, TransportService } from '@veeam-vspc/shared/generic/core';
import type { BaseRequestData } from '@veeam-vspc/shared/generic/interfaces';

import type {
    ChangeFilter,
    ChangePage,
    ChangePageRequest,
    CompareRequest,
    Comparison,
    Dashboard,
    DashboardRequest,
    DriftServer,
    ExportFile,
    ExportFormat,
    OperationResult,
    PluginSettings,
    PortalMenu,
} from './models';

/**
 * The plugin's own API through the portal's transport, which owns the token and its refresh; a plugin
 * call supplies its own `appMountPath` prefix and turns the configured portal ones off.
 *
 * A failed call rejects with the response body, `{ errors: [{ message, type, code }] }`, and the transport
 * also shows the portal's error dialog for it unless the call says `notShowDefaultError`. The calls here
 * keep the dialog away, because the page that makes them shows the reason itself (`errorMessage` reads it),
 * and an operator should not see one failure twice. A caller with no place of its own to show a failure,
 * such as the grid's data loader, passes `showDefaultError` and leaves the telling to the portal.
 */
const pluginRequest = (showDefaultError: boolean): Partial<TransportRequestOptions> => ({
    skipBaseUrl: true,
    skipRestPrefix: true,
    notShowDefaultError: !showDefaultError,
});

const at = (url: string) => `${appMountPath}${url}`;

export class PluginApi {
    constructor(private readonly transport: TransportService<unknown>) {}

    get<TResponse>(url: string, showDefaultError = false): Promise<TResponse> {
        return this.transport.get<unknown, TResponse>(at(url), undefined, pluginRequest(showDefaultError));
    }

    // The transport intersects every body with its own two optional flags, so the cast happens once
    // here rather than at every call site.
    post<TBody, TResponse>(url: string, body?: TBody, showDefaultError = false): Promise<TResponse> {
        return this.transport.post<TBody, TResponse>(at(url), body as (TBody & BaseRequestData) | undefined, pluginRequest(showDefaultError));
    }

    put<TBody, TResponse>(url: string, body: TBody, showDefaultError = false): Promise<TResponse> {
        return this.transport.put<TBody, TResponse>(at(url), body as TBody & BaseRequestData, pluginRequest(showDefaultError));
    }

    getDashboard(request: DashboardRequest): Promise<Dashboard> {
        return this.post('/api/v1/drift/dashboard', request);
    }

    /** `showDefaultError` is for the loader of a grid, which has no place of its own for a failure. */
    getChanges(request: ChangePageRequest, showDefaultError = false): Promise<ChangePage> {
        return this.post('/api/v1/drift/changes/page', request, showDefaultError);
    }

    reviewChanges(ids: string[], reviewed: boolean, comment = ''): Promise<OperationResult> {
        return this.post('/api/v1/drift/changes/review', { ids, reviewed, comment });
    }

    exportChanges(filter: ChangeFilter, format: ExportFormat): Promise<ExportFile> {
        return this.post('/api/v1/drift/changes/export', { filter, format });
    }

    compareDays(request: CompareRequest): Promise<Comparison> {
        return this.post('/api/v1/drift/compare', request);
    }

    getServers(): Promise<{ items: DriftServer[] }> {
        return this.get('/api/v1/servers');
    }

    selectServers(serverUids: string[], scanned: boolean): Promise<OperationResult> {
        return this.put('/api/v1/servers/selection', { serverUids, scanned });
    }

    /** Queues the scans and returns at once. Without servers: all that are not excluded. */
    scanServers(serverUids?: string[]): Promise<OperationResult> {
        return this.post('/api/v1/servers/scan', serverUids ? { serverUids } : { allServers: true });
    }

    getSettings(): Promise<PluginSettings> {
        return this.get('/api/v1/settings');
    }

    saveSettings(settings: PluginSettings): Promise<PluginSettings> {
        return this.put('/api/v1/settings', settings);
    }

    getPortalMenu(): Promise<PortalMenu> {
        return this.get('/api/v1/settings/menu');
    }

    savePortalMenu(menu: PortalMenu): Promise<PortalMenu> {
        return this.put('/api/v1/settings/menu', menu);
    }

    getAbout(): Promise<{ version: string }> {
        return this.get('/api/v1/about');
    }
}
