import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { Button, BUTTON_VIEW, Checkbox, Combobox, CONTROL_WIDTH, FieldLayout, MODAL_VIEW, NOTEBAR_STATUS, STACK_ALIGN, STACK_DIRECTION, STACK_GAP, StackView, Text, useModal } from '@veeam/components';
import { NoteBarSh, PortalSpinner } from '@veeam-vspc/shared/components';
import { useTranslation } from 'react-i18next';
import { useLocation, useNavigate } from 'react-router-dom';

import type { ChangeCategory, ChangeFilter, DashboardCell, DashboardRequest, DashboardRow, DriftServer } from '#/core/api';
import type { Tone } from '#/core/helpers';
import type { ServerChoice } from '#/views/components';

import { pageAddress } from '#/configs/enums';
import { usePluginApi } from '#/core/api';
import { addDays, cellState, tones } from '#/core/helpers';
import { usePolledResource } from '#/core/hooks';
import { PanelView, ServerPicker, TextWrap } from '#/views/components';

import { DayPanel } from './DayPanel';
import { DriftRecap } from './DriftRecap';
import { DriftTimeline } from './DriftTimeline';

const RefreshInterval = 60_000;
const PageSize = 50;
const Ranges = [7, 14, 30];

/** Which marks to show. A risky change is always one of a job or a server, so the filter of the service has two parts. */
const filterOf = (tone?: Tone): { categories?: ChangeCategory[]; onlyRisky?: boolean } =>
    tone === 'risky' ? { onlyRisky: true } : tone ? { categories: [({ job: 'Job', server: 'Server', restore: 'Restore' } as const)[tone]] } : {};

/** What changed on which backup server on which day. */
export const DashboardPage: React.FC = () => {
    const { t } = useTranslation();
    const api = usePluginApi();
    const navigate = useNavigate();
    const { pathname } = useLocation();
    const [servers, setServers] = useState<DriftServer[]>([]);
    const [choice, setChoice] = useState<ServerChoice>({});
    const [days, setDays] = useState(14);
    const [lastDay, setLastDay] = useState<string>();
    const [tone, setTone] = useState<Tone>();
    const [onlyUnreviewed, setOnlyUnreviewed] = useState(false);
    const [onlyWithChanges, setOnlyWithChanges] = useState(false);
    const [offset, setOffset] = useState(0);
    const [version, setVersion] = useState(0);

    useEffect(() => {
        api.getServers()
            .then(({ items }) => setServers(items))
            .catch(() => undefined);
    }, [api]);

    const common = useMemo(() => ({ ...choice, ...filterOf(tone), onlyUnreviewed }), [choice, tone, onlyUnreviewed]);
    const request = useMemo<DashboardRequest>(() => ({ ...common, days, lastDay, onlyWithChanges, offset, limit: PageSize }), [common, days, lastDay, onlyWithChanges, offset]);
    // The version is no part of the request: a review changes it, to load the same again.
    const load = useCallback(() => api.getDashboard(request), [api, request, version]);
    const { data, failed } = usePolledResource(load, RefreshInterval);

    const [panel, panelActions] = useModal<{ title: string; filter: ChangeFilter; hint?: string }>({
        view: MODAL_VIEW.sidePanel,
        render: ({ deactivate, data: opened }) =>
            opened ? (
                <DayPanel
                    {...opened}
                    onReviewed={() => setVersion(value => value + 1)}
                    onClose={deactivate}
                />
            ) : (
                <></>
            ),
    });

    const names: Record<Tone, string> = { risky: t($ => $.RISKY_CHANGES), job: t($ => $.JOB_CHANGES), server: t($ => $.SERVER_CHANGES), restore: t($ => $.RESTORES) };
    const openServerDay = (server: { serverUid: string; serverName: string }, day: string, hint?: string) =>
        panelActions.activate({ title: `${server.serverName}, ${day}`, filter: { ...common, companyUid: undefined, serverUid: server.serverUid, fromDay: day, toDay: day }, hint });
    const openCell = (row: DashboardRow, cell: DashboardCell) =>
        openServerDay(row, cell.day, cell.scans > 0 ? undefined : cell.failedScans > 0 ? t($ => $.DAY_FAILED) : cellState(cell) === 'unknown' ? t($ => $.DAY_UNKNOWN) : undefined);
    const last = data?.days.at(-1);
    const reset = (change: () => void) => {
        setOffset(0);
        change();
    };

    return (
        <StackView
            direction={STACK_DIRECTION.column}
            align={STACK_ALIGN.fill}
        >
            <PanelView>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, alignItems: 'flex-end' }}>
                    <ServerPicker
                        servers={servers}
                        value={choice}
                        onChange={value => reset(() => setChoice(value))}
                    />
                    <FieldLayout label={t($ => $.SHOW)}>
                        <Combobox
                            data={['all' as const, ...tones]}
                            valueGetter={item => item}
                            textGetter={item => (item === 'all' ? t($ => $.EVERYTHING) : names[item])}
                            value={tone ?? 'all'}
                            onChange={value => reset(() => setTone(tones.find(item => item === value)))}
                            width={CONTROL_WIDTH.s}
                        />
                    </FieldLayout>
                    <FieldLayout label={t($ => $.DAYS)}>
                        <Combobox
                            data={Ranges}
                            valueGetter={item => item}
                            textGetter={item => t($ => $.NUMBER_OF_DAYS, { count: item })}
                            value={days}
                            onChange={value => value && setDays(value)}
                            width={CONTROL_WIDTH.xs}
                        />
                    </FieldLayout>
                    <StackView gap={STACK_GAP.s}>
                        <Button
                            view={BUTTON_VIEW.secondary}
                            disabled={!last}
                            onClick={() => last && setLastDay(addDays(last, -days))}
                        >
                            {t($ => $.EARLIER)}
                        </Button>
                        <Button
                            view={BUTTON_VIEW.secondary}
                            disabled={!last || !data || last >= data.today}
                            onClick={() => last && data && setLastDay(addDays(last, days) >= data.today ? undefined : addDays(last, days))}
                        >
                            {t($ => $.LATER)}
                        </Button>
                    </StackView>
                </div>
                <StackView gap={STACK_GAP.m}>
                    <Checkbox
                        checked={onlyWithChanges}
                        onChange={value => reset(() => setOnlyWithChanges(value))}
                    >
                        {t($ => $.ONLY_WITH_CHANGES)}
                    </Checkbox>
                    <Checkbox
                        checked={onlyUnreviewed}
                        onChange={value => reset(() => setOnlyUnreviewed(value))}
                    >
                        {t($ => $.ONLY_UNREVIEWED)}
                    </Checkbox>
                </StackView>
            </PanelView>
            {data && data.rows.length > 0 && (
                <DriftRecap
                    dashboard={data}
                    onOpen={openServerDay}
                />
            )}
            <PanelView>
                {failed && <NoteBarSh status={NOTEBAR_STATUS.error}>{t($ => $.REQUEST_FAILED)}</NoteBarSh>}
                {!data && !failed && <PortalSpinner />}
                {data?.rows.length === 0 && (
                    <>
                        <TextWrap>{t($ => $.NO_SERVERS_TO_SHOW)}</TextWrap>
                        <div>
                            <Button
                                view={BUTTON_VIEW.secondary}
                                onClick={() => void navigate(pageAddress('Servers', pathname))}
                            >
                                {t($ => $.OPEN_PAGE, { page: t($ => $.SERVERS_AND_SCHEDULE) })}
                            </Button>
                        </div>
                    </>
                )}
                {data && data.rows.length > 0 && (
                    <>
                        <DriftTimeline
                            dashboard={data}
                            onOpen={openCell}
                            onOpenDay={day => panelActions.activate({ title: t($ => $.ALL_SERVERS_TITLE, { day }), filter: { ...common, fromDay: day, toDay: day } })}
                        />
                        <TextWrap>{t($ => $.DAYS_ARE_OF, { zone: data.timeZone })}</TextWrap>
                    </>
                )}
                {data && data.paging.total > PageSize && (
                    <StackView
                        gap={STACK_GAP.s}
                        align={STACK_ALIGN.center}
                    >
                        <Button
                            view={BUTTON_VIEW.secondary}
                            disabled={offset === 0}
                            onClick={() => setOffset(Math.max(0, offset - PageSize))}
                        >
                            {t($ => $.PREVIOUS_SERVERS)}
                        </Button>
                        <Text>{`${offset + 1} - ${offset + data.rows.length} / ${data.paging.total}`}</Text>
                        <Button
                            view={BUTTON_VIEW.secondary}
                            disabled={offset + data.rows.length >= data.paging.total}
                            onClick={() => setOffset(offset + PageSize)}
                        >
                            {t($ => $.NEXT_SERVERS)}
                        </Button>
                    </StackView>
                )}
            </PanelView>
            {panel}
        </StackView>
    );
};
