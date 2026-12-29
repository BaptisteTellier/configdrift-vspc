import React, { useEffect, useState } from 'react';
import { Button, BUTTON_VIEW, DatetimeInput, FieldLayout, INDENT, NOTEBAR_STATUS, STACK_ALIGN, STACK_DIRECTION, StackView, Text } from '@veeam/components';
import { Heading, NoteBarSh, PortalSpinner } from '@veeam-vspc/shared/components';
import { useTranslation } from 'react-i18next';

import type { Comparison, DriftServer } from '#/core/api';
import type { ServerChoice } from '#/views/components';

import { usePluginApi } from '#/core/api';
import { dataSelectors } from '#/core/constants';
import { addDays, errorMessage, localDay } from '#/core/helpers';
import { ChangeCard, PanelView, ServerPicker, TextWrap } from '#/views/components';

const at = (day: string) => new Date(`${day}T12:00:00`);

/** The configuration of one backup server on two days, side by side: only what differs in the end, and not each step. */
export const ComparePage: React.FC = () => {
    const { t } = useTranslation();
    const api = usePluginApi();
    const [servers, setServers] = useState<DriftServer[]>();
    const [choice, setChoice] = useState<ServerChoice>({});
    const [from, setFrom] = useState<Date | null>(() => at(addDays(localDay(), -7)));
    const [to, setTo] = useState<Date | null>(() => at(localDay()));
    const [result, setResult] = useState<Comparison>();
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');

    useEffect(() => {
        api.getServers()
            .then(({ items }) => {
                setServers(items);
                if (items.length === 1) {
                    setChoice({ serverUid: items[0].uid });
                }
            })
            .catch(reason => setError(errorMessage(reason, t($ => $.REQUEST_FAILED))));
    }, [api]);

    const compare = (serverUid: string, start: Date, end: Date) => {
        setBusy(true);
        setError('');
        setResult(undefined);
        api.compareDays({ serverUid, fromDay: localDay(start), toDay: localDay(end) })
            .then(setResult)
            .catch(reason => setError(errorMessage(reason, t($ => $.REQUEST_FAILED))))
            .finally(() => setBusy(false));
    };

    const firstScan = servers?.find(server => server.uid === choice.serverUid)?.firstScanAt;

    return (
        <StackView
            direction={STACK_DIRECTION.column}
            align={STACK_ALIGN.fill}
        >
            <PanelView>
                <TextWrap>{t($ => $.COMPARE_INTRO)}</TextWrap>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, alignItems: 'flex-end' }}>
                    <ServerPicker
                        servers={servers ?? []}
                        value={choice}
                        onChange={setChoice}
                    />
                    <FieldLayout label={t($ => $.FROM_DAY)}>
                        <DatetimeInput
                            value={from ?? undefined}
                            onChange={setFrom}
                        />
                    </FieldLayout>
                    <FieldLayout label={t($ => $.TO_DAY)}>
                        <DatetimeInput
                            value={to ?? undefined}
                            onChange={setTo}
                        />
                    </FieldLayout>
                    <Button
                        view={BUTTON_VIEW.primary}
                        disabled={busy || !choice.serverUid || !from || !to || localDay(from) >= localDay(to)}
                        onClick={() => choice.serverUid && from && to && compare(choice.serverUid, from, to)}
                    >
                        {t($ => $.COMPARE)}
                    </Button>
                </div>
                {firstScan && <Text>{t($ => $.FIRST_SCAN, { day: localDay(new Date(firstScan)) })}</Text>}
                {error && (
                    <NoteBarSh status={NOTEBAR_STATUS.error}>
                        <TextWrap>{error}</TextWrap>
                    </NoteBarSh>
                )}
            </PanelView>
            {busy && <PortalSpinner />}
            {result && (
                <PanelView>
                    <div data-selector-id={dataSelectors.compare.result}>
                        <Heading
                            level={2}
                            trailer={INDENT.s}
                        >
                            {t($ => $.COMPARE_RESULT, { count: result.items.length, unchanged: result.unchanged })}
                        </Heading>
                    </div>
                    {result.notes.length > 0 && (
                        <NoteBarSh status={NOTEBAR_STATUS.info}>
                            <TextWrap>{result.notes.join(' ')}</TextWrap>
                        </NoteBarSh>
                    )}
                    {result.items.map((item, index) => (
                        <ChangeCard
                            key={index}
                            change={item}
                        />
                    ))}
                </PanelView>
            )}
        </StackView>
    );
};
