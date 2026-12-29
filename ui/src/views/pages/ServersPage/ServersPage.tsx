import React, { useCallback, useEffect, useState } from 'react';
import { Button, BUTTON_VIEW, Checkbox, Combobox, FieldLayout, FormLayout, INDENT, LinkButton, NOTEBAR_STATUS, NumberInput, STACK_ALIGN, STACK_DIRECTION, STACK_GAP, StackView } from '@veeam/components';
import { Heading, NoteBarSh, PortalSpinner } from '@veeam-vspc/shared/components';
import { StatusTypes } from '@veeam-vspc/shared/vspc/helpers';
import { useTranslation } from 'react-i18next';

import type { DriftServer, OperationResult, PluginSettings } from '#/core/api';

import { usePluginApi } from '#/core/api';
import { dataSelectors } from '#/core/constants';
import { errorMessage, isScanning, scanStatus } from '#/core/helpers';
import { usePolledResource } from '#/core/hooks';
import { DataTable, GridDateColumn, PanelView, StatusCell, TextWrap } from '#/views/components';

const Intervals = [1, 2, 4, 6, 8, 12, 24];
const SlowRefresh = 60_000;
const FastRefresh = 4_000;

/** Which backup servers are scanned and how often, and the last scan of each. */
export const ServersPage: React.FC = () => {
    const { t } = useTranslation();
    const api = usePluginApi();
    const [settings, setSettings] = useState<PluginSettings>();
    const [scanning, setScanning] = useState(false);
    const [version, setVersion] = useState(0);
    const [busy, setBusy] = useState(false);
    const [note, setNote] = useState<{ status: NOTEBAR_STATUS; text: string }>();

    const fail = (reason: unknown) => setNote({ status: NOTEBAR_STATUS.error, text: errorMessage(reason, t($ => $.REQUEST_FAILED)) });
    const load = useCallback(
        () =>
            api.getServers().then(({ items }) => {
                setScanning(items.some(isScanning));
                return items;
            }),
        [api, version],
    );
    const { data: servers, failed } = usePolledResource(load, scanning ? FastRefresh : SlowRefresh);

    useEffect(() => {
        api.getSettings().then(setSettings).catch(fail);
    }, [api]);

    const run = (action: () => Promise<OperationResult>) => {
        setBusy(true);
        setNote(undefined);
        action()
            .then(result => {
                setNote({ status: NOTEBAR_STATUS.info, text: result.message });
                setVersion(value => value + 1);
            })
            .catch(fail)
            .finally(() => setBusy(false));
    };

    const save = (changed: PluginSettings) => {
        setBusy(true);
        setNote(undefined);
        api.saveSettings(changed)
            .then(saved => {
                setSettings(saved);
                setNote({ status: NOTEBAR_STATUS.success, text: t($ => $.SETTINGS_SAVED) });
                setVersion(value => value + 1);
            })
            .catch(fail)
            .finally(() => setBusy(false));
    };

    const status = (server: DriftServer) => {
        const texts = { Queued: t($ => $.SCAN_QUEUED), Running: t($ => $.SCAN_RUNNING), Completed: t($ => $.SCAN_COMPLETED), Failed: t($ => $.SCAN_FAILED) };
        const notes = server.lastNotes ?? [];
        return (
            <StatusCell
                status={server.lastState === 'Completed' && notes.length > 0 ? StatusTypes.Warning : scanStatus(server.lastState)}
                text={server.lastState ? texts[server.lastState] : t($ => $.NOT_SCANNED_YET)}
                message={server.lastError || notes.join('\n') || undefined}
            />
        );
    };

    return (
        <StackView
            direction={STACK_DIRECTION.column}
            align={STACK_ALIGN.fill}
        >
            <PanelView>
                <TextWrap>{t($ => $.SERVERS_INTRO)}</TextWrap>
                <div>
                    <Button
                        view={BUTTON_VIEW.primary}
                        disabled={busy || !servers?.some(server => server.scanned)}
                        onClick={() => run(() => api.scanServers())}
                    >
                        {t($ => $.SCAN_ALL)}
                    </Button>
                </div>
                {note && (
                    <NoteBarSh status={note.status}>
                        <TextWrap>{note.text}</TextWrap>
                    </NoteBarSh>
                )}
                {failed && <NoteBarSh status={NOTEBAR_STATUS.error}>{t($ => $.REQUEST_FAILED)}</NoteBarSh>}
                {!servers && !failed && <PortalSpinner />}
                {servers?.length === 0 && <TextWrap>{t($ => $.NO_SERVERS)}</TextWrap>}
                {servers && servers.length > 0 && (
                    <div data-selector-id={dataSelectors.servers.table}>
                        <DataTable
                            label={t($ => $.SERVERS_AND_SCHEDULE)}
                            columns={[t($ => $.TENANT), t($ => $.BACKUP_SERVER), t($ => $.VERSION), t($ => $.LAST_SCAN), t($ => $.STATUS), t($ => $.NEXT_SCAN), t($ => $.ACTIONS)].map(title => ({
                                title,
                                numeric: false,
                            }))}
                            rows={servers.map(server => [
                                server.companyName || '-',
                                server.name,
                                server.version || '-',
                                server.lastScanAt ? <GridDateColumn value={server.lastScanAt} /> : '-',
                                server.scanned ? (
                                    status(server)
                                ) : (
                                    <StatusCell
                                        status={StatusTypes.Disabled}
                                        text={t($ => $.EXCLUDED)}
                                    />
                                ),
                                server.nextScanAt ? <GridDateColumn value={server.nextScanAt} /> : '-',
                                <StackView
                                    key='actions'
                                    gap={STACK_GAP.m}
                                    align={STACK_ALIGN.center}
                                >
                                    <LinkButton
                                        disabled={busy || isScanning(server)}
                                        onClick={() => run(() => api.scanServers([server.uid]))}
                                    >
                                        {t($ => $.SCAN_NOW)}
                                    </LinkButton>
                                    <LinkButton
                                        disabled={busy}
                                        onClick={() => run(() => api.selectServers([server.uid], !server.scanned))}
                                    >
                                        {server.scanned ? t($ => $.EXCLUDE) : t($ => $.INCLUDE)}
                                    </LinkButton>
                                </StackView>,
                            ])}
                        />
                    </div>
                )}
            </PanelView>
            {settings && (
                <PanelView>
                    <Heading
                        level={2}
                        trailer={INDENT.s}
                    >
                        {t($ => $.SCHEDULE)}
                    </Heading>
                    <Checkbox
                        checked={settings.scheduleEnabled}
                        onChange={scheduleEnabled => setSettings({ ...settings, scheduleEnabled })}
                    >
                        {t($ => $.SCAN_ON_SCHEDULE)}
                    </Checkbox>
                    <FormLayout>
                        <FieldLayout
                            label={t($ => $.INTERVAL)}
                            helpText={t($ => $.INTERVAL_HINT)}
                        >
                            <Combobox
                                data={Intervals.includes(settings.intervalHours) ? Intervals : [...Intervals, settings.intervalHours].sort((a, b) => a - b)}
                                valueGetter={hours => hours}
                                textGetter={hours => t($ => $.EVERY_HOURS, { count: hours })}
                                value={settings.intervalHours}
                                onChange={hours => hours && setSettings({ ...settings, intervalHours: hours })}
                            />
                        </FieldLayout>
                        <FieldLayout
                            label={t($ => $.KEEP_DAYS)}
                            helpText={t($ => $.KEEP_DAYS_HINT)}
                        >
                            <NumberInput
                                value={settings.keepDays}
                                minValue={7}
                                maxValue={1825}
                                onChange={value => setSettings({ ...settings, keepDays: value ?? 0 })}
                            />
                        </FieldLayout>
                    </FormLayout>
                    <Checkbox
                        checked={settings.raiseAlarms}
                        onChange={raiseAlarms => setSettings({ ...settings, raiseAlarms })}
                    >
                        {t($ => $.RAISE_ALARMS)}
                    </Checkbox>
                    <div>
                        <Button
                            view={BUTTON_VIEW.secondary}
                            disabled={busy}
                            onClick={() => save(settings)}
                        >
                            {t($ => $.SAVE)}
                        </Button>
                    </div>
                </PanelView>
            )}
        </StackView>
    );
};
