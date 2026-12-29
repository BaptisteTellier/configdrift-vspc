import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
    ACTION_VIEW,
    Checkbox,
    Combobox,
    CONTROL_WIDTH,
    DatePeriod,
    FieldLayout,
    LinkButton,
    MODAL_VIEW,
    NOTEBAR_STATUS,
    SIDE_PANEL_SIZE,
    SidePanel,
    STACK_ALIGN,
    STACK_DIRECTION,
    STACK_GAP,
    StackView,
    TextInput,
    TOOLBAR_ITEM_TYPE,
    useModal,
} from '@veeam/components';
import { ArrowDownload, Checkmark } from '@veeam/icons';
import { Grid, NoteBarSh, ToolbarSh, useGridApi } from '@veeam-vspc/shared/components';
import { createAndDownloadFile, StatusTypes } from '@veeam-vspc/shared/vspc/helpers';
import { observer } from 'mobx-react-lite';
import { useTranslation } from 'react-i18next';

import type { Change, ChangeFilter, DriftServer, ExportFormat } from '#/core/api';
import type { Tone } from '#/core/helpers';
import type { ServerChoice } from '#/views/components';
import type { DatePeriodValue } from '@veeam/components';
import type { GridColumnProps, GridStore } from '@veeam-vspc/shared/components';

import { usePluginApi } from '#/core/api';
import { dataSelectors } from '#/core/constants';
import { errorMessage, isOpen, localDay, toneOf, tones } from '#/core/helpers';
import { ChangeCard, GridDateColumn, PanelView, ServerPicker, StatusCell, TextWrap, ToneMark } from '#/views/components';

type ChangeRow = Change & { rowKey: string };

interface ToolbarProps {
    busy: boolean;
    onReview: (ids: string[]) => void;
    onExport: (format: ExportFormat) => void;
}

const ChangesToolbar: React.FC<ToolbarProps> = observer(({ busy, onReview, onExport }) => {
    const { t } = useTranslation();
    const open = (useGridApi<ChangeRow, unknown, object>()?.selected ?? []).filter(isOpen);

    return (
        <ToolbarSh
            isLastToolbar
            items={[
                {
                    type: TOOLBAR_ITEM_TYPE.button,
                    iconSrc: <Checkmark />,
                    text: t($ => $.MARK_REVIEWED),
                    disabled: busy || open.length === 0,
                    onClick: () => onReview(open.map(change => change.id)),
                },
                { type: TOOLBAR_ITEM_TYPE.separator },
                { type: TOOLBAR_ITEM_TYPE.button, iconSrc: <ArrowDownload />, text: t($ => $.EXPORT_CSV), disabled: busy, onClick: () => onExport('Csv') },
                { type: TOOLBAR_ITEM_TYPE.button, iconSrc: <ArrowDownload />, text: t($ => $.EXPORT_HTML), disabled: busy, onClick: () => onExport('Html') },
            ]}
        />
    );
});

/** Every change as a list, to search, to review and to export. */
export const ChangesPage: React.FC = () => {
    const { t } = useTranslation();
    const api = usePluginApi();
    const gridApi = useRef<GridStore<ChangeRow, unknown, object>>(undefined);
    const [servers, setServers] = useState<DriftServer[]>([]);
    const [choice, setChoice] = useState<ServerChoice>({});
    const [tone, setTone] = useState<Tone>();
    const [onlyUnreviewed, setOnlyUnreviewed] = useState(false);
    const [search, setSearch] = useState('');
    const [period, setPeriod] = useState<DatePeriodValue>([]);
    const [busy, setBusy] = useState(false);
    const [note, setNote] = useState<{ status: NOTEBAR_STATUS; text: string }>();

    useEffect(() => {
        api.getServers()
            .then(({ items }) => setServers(items))
            .catch(() => undefined);
    }, [api]);

    const filter = useMemo<ChangeFilter>(
        () => ({
            ...choice,
            search: search.trim() || undefined,
            onlyUnreviewed,
            onlyRisky: tone === 'risky',
            categories: tone && tone !== 'risky' ? [({ job: 'Job', server: 'Server', restore: 'Restore' } as const)[tone]] : undefined,
            fromDay: period[0] && localDay(period[0]),
            toDay: period[0] && localDay(period[1] ?? period[0]),
        }),
        [choice, search, onlyUnreviewed, tone, period],
    );

    // The grid reads its loader at every fetch, and does not fetch when it changes.
    const current = useRef(filter);
    current.current = filter;
    const isFirst = useRef(true);
    useEffect(() => {
        if (isFirst.current) {
            isFirst.current = false;
            return undefined;
        }

        const timer = setTimeout(() => gridApi.current?.reloadGrid(), 300);
        return () => clearTimeout(timer);
    }, [filter]);

    const run = useCallback(
        (action: () => Promise<unknown>) => {
            setBusy(true);
            setNote(undefined);
            action()
                .catch(reason => setNote({ status: NOTEBAR_STATUS.error, text: errorMessage(reason, t($ => $.REQUEST_FAILED)) }))
                .finally(() => setBusy(false));
        },
        [t],
    );

    const review = (ids: string[]) =>
        run(() =>
            api.reviewChanges(ids, true).then(result => {
                setNote({ status: NOTEBAR_STATUS.success, text: result.message });
                gridApi.current?.reloadGrid();
            }),
        );

    const [panel, panelActions] = useModal<Change>({
        view: MODAL_VIEW.sidePanel,
        render: ({ deactivate, data }) =>
            data ? (
                <SidePanel
                    title={data.objectName}
                    size={SIDE_PANEL_SIZE.l}
                    onRequestClose={deactivate}
                    actions={[{ text: t($ => $.CLOSE), view: ACTION_VIEW.secondary, onClick: () => deactivate() }]}
                >
                    <ChangeCard
                        change={data}
                        showServer
                    />
                </SidePanel>
            ) : (
                <></>
            ),
    });

    const names: Record<Tone, string> = { risky: t($ => $.RISKY_CHANGES), job: t($ => $.JOB_CHANGES), server: t($ => $.SERVER_CHANGES), restore: t($ => $.RESTORES) };
    const actions = { Added: t($ => $.ACTION_ADDED), Removed: t($ => $.ACTION_REMOVED), Changed: t($ => $.ACTION_CHANGED), Restored: t($ => $.ACTION_RESTORED) };
    const summary = (change: Change) =>
        change.reasons[0] ?? (change.category === 'Restore' ? [change.initiatedBy, change.result].filter(Boolean).join(', ') : change.fields.map(field => field.label).join(', '));

    const columns: GridColumnProps<ChangeRow>[] = [
        { id: 'tone', title: t($ => $.TYPE), cell: row => <ToneMark tone={toneOf(row)} />, width: 90, isSortable: false },
        { id: 'occurredAt', title: t($ => $.TIME), cell: row => <GridDateColumn value={row.occurredAt} />, width: 170, isSortable: false },
        { id: 'companyName', title: t($ => $.TENANT), cell: row => row.companyName || '-', minWidth: 130, isSortable: false },
        { id: 'serverName', title: t($ => $.BACKUP_SERVER), cell: row => row.serverName, minWidth: 130, isSortable: false },
        { id: 'objectName', title: t($ => $.OBJECT), cell: row => <LinkButton onClick={() => panelActions.activate(row)}>{row.category === 'Restore' ? row.objectName : `${row.kind}: ${row.objectName}`}</LinkButton>, minWidth: 220, isSortable: false },
        { id: 'action', title: t($ => $.ACTION), cell: row => actions[row.action], width: 110, isSortable: false },
        { id: 'summary', title: t($ => $.WHAT), cell: row => summary(row) || '-', minWidth: 240, isSortable: false },
        {
            id: 'review',
            title: t($ => $.REVIEW),
            cell: row =>
                row.category === 'Restore' ? (
                    '-'
                ) : (
                    <StatusCell
                        status={row.reviewedAt ? StatusTypes.Success : StatusTypes.Pending}
                        text={row.reviewedAt ? t($ => $.REVIEWED) : t($ => $.OPEN)}
                    />
                ),
            width: 130,
            isSortable: false,
        },
    ];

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
                        onChange={setChoice}
                    />
                    <FieldLayout label={t($ => $.SHOW)}>
                        <Combobox
                            data={['all' as const, ...tones]}
                            valueGetter={item => item}
                            textGetter={item => (item === 'all' ? t($ => $.EVERYTHING) : names[item])}
                            value={tone ?? 'all'}
                            onChange={value => setTone(tones.find(item => item === value))}
                            width={CONTROL_WIDTH.s}
                        />
                    </FieldLayout>
                    <FieldLayout label={t($ => $.PERIOD)}>
                        <DatePeriod
                            value={period}
                            onChange={setPeriod}
                        />
                    </FieldLayout>
                    <FieldLayout label={t($ => $.SEARCH)}>
                        <TextInput
                            value={search}
                            maxLength={125}
                            onChange={setSearch}
                            width={CONTROL_WIDTH.m}
                        />
                    </FieldLayout>
                </div>
                <StackView gap={STACK_GAP.m}>
                    <Checkbox
                        checked={onlyUnreviewed}
                        onChange={setOnlyUnreviewed}
                    >
                        {t($ => $.ONLY_UNREVIEWED)}
                    </Checkbox>
                </StackView>
                {note && (
                    <NoteBarSh status={note.status}>
                        <TextWrap>{note.text}</TextWrap>
                    </NoteBarSh>
                )}
            </PanelView>
            <Grid<ChangeRow, unknown, object>
                // Keys the saved columns of every user. Never change it after a release.
                stateId='ConfigDrift.Changes'
                data-selector-id={dataSelectors.changes.grid}
                api={gridApi}
                columns={columns}
                defaultColumnMinWidth={70}
                selection={{ field: 'rowKey', checkbox: true, multiple: true }}
                accessibility={{ grid: { ariaLabel: t($ => $.CHANGES) } }}
                texts={{ empty: t($ => $.NO_CHANGES) }}
                data={({ start, limit }) =>
                    api.getChanges({ filter: current.current, offset: start, limit }, true).then(page => ({
                        data: page.items.map(change => ({ ...change, rowKey: change.id })),
                        meta: { pagingInfo: { total: page.paging.total } },
                    }))
                }
                toolbar={
                    <ChangesToolbar
                        busy={busy}
                        onReview={review}
                        onExport={format => run(() => api.exportChanges(current.current, format).then(file => void createAndDownloadFile(file.fileName, file.content)))}
                    />
                }
            />
            {panel}
        </StackView>
    );
};
