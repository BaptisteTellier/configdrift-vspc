import { StatusTypes } from '@veeam-vspc/shared/vspc/helpers';

import type { Change, ChangeCategory, DashboardCell, DashboardDay, DriftServer, ScanState } from '#/core/api';

/** What a mark on the dashboard stands for. A risky change has its own, whatever it is about. */
export type Tone = 'risky' | 'job' | 'server' | 'restore';

export const tones: Tone[] = ['risky', 'job', 'server', 'restore'];

/** Only a risk is loud. The others differ by their shape. */
export const toneColor: Record<Tone, string> = { risky: '#C9302C', job: '#5B6B7B', server: '#5B6B7B', restore: '#8FA3B8' };

/** The line of a backup server. */
export const laneColor = '#5B6B7B';

export const toneOf = ({ risky, category }: { risky: boolean; category: ChangeCategory }): Tone =>
    risky ? 'risky' : ({ Job: 'job', Server: 'server', Restore: 'restore' } as const)[category];

export const countOf = (cell: DashboardCell | DashboardDay, tone: Tone): number => ({ risky: cell.risky, job: cell.jobs, server: cell.servers, restore: cell.restores })[tone];

/** How many of them nobody has reviewed. A restore is a fact and nothing to review. */
export const openOf = (cell: DashboardCell, tone: Tone): number => ({ risky: cell.riskyUnreviewed, job: cell.jobsUnreviewed, server: cell.serversUnreviewed, restore: 0 })[tone];

/** One, a few, or many: more steps would not be told apart. */
export const markSize = (count: number): number => (count >= 4 ? 18 : count >= 2 ? 14 : 11);

/** The bar of a day from top to bottom, the risky part first. What is there has at least two pixels. */
export const barParts = (day: DashboardDay, highest: number, height: number): { tone: Tone; y: number; height: number }[] => {
    let bottom = height;
    return [...tones]
        .reverse()
        .filter(tone => countOf(day, tone) > 0)
        .map(tone => {
            const part = Math.max(2, (countOf(day, tone) / highest) * (height - 8));
            bottom -= part;
            const placed = { tone, y: bottom, height: part };
            // A gap between two parts.
            bottom -= 1;
            return placed;
        })
        .reverse();
};

export type CellState = 'changes' | 'quiet' | 'failed' | 'unknown';

/** A day without a scan is unknown. It must not look like a day without a change. */
export const cellState = (cell: DashboardCell): CellState =>
    tones.some(tone => countOf(cell, tone) > 0) ? 'changes' : cell.scans > 0 ? 'quiet' : cell.failedScans > 0 ? 'failed' : 'unknown';

/** "2026-12-28" plus a number of days. In UTC, so that no time zone moves the day. */
export const addDays = (day: string, days: number): string => {
    const date = new Date(`${day}T00:00:00Z`);
    date.setUTCDate(date.getUTCDate() + days);
    return date.toISOString().slice(0, 10);
};

/** The day as the calendar of the browser says it, for a first choice before the service answers. */
export const localDay = (date = new Date()): string => `${date.getFullYear()}-${`${date.getMonth() + 1}`.padStart(2, '0')}-${`${date.getDate()}`.padStart(2, '0')}`;

export const dayParts = (day: string): { weekday: string; date: string } => {
    const date = new Date(`${day}T00:00:00Z`);
    return {
        weekday: date.toLocaleDateString('en', { weekday: 'short', timeZone: 'UTC' }),
        date: date.toLocaleDateString('en', { day: 'numeric', month: 'short', timeZone: 'UTC' }),
    };
};

export interface Tenant {
    uid: string;
    name: string;
}

/** The companies that have a backup server, each once. */
export const tenantsOf = (servers: readonly DriftServer[], unnamed: string): Tenant[] =>
    [...new Map(servers.map(server => [server.companyUid, { uid: server.companyUid, name: server.companyName || unnamed }])).values()].sort((a, b) => a.name.localeCompare(b.name));

export const isScanning = (server: DriftServer): boolean => server.lastState === 'Queued' || server.lastState === 'Running';

export const scanStatus = (state?: ScanState): StatusTypes =>
    state === undefined ? StatusTypes.NotSet : { Queued: StatusTypes.Pending, Running: StatusTypes.Running, Completed: StatusTypes.Success, Failed: StatusTypes.Error }[state];

/** A restore is a fact and nothing to approve. */
export const isOpen = (change: Change): boolean => change.category !== 'Restore' && !change.reviewedAt;
