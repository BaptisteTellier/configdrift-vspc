import React, { useCallback, useEffect, useState } from 'react';
import { ACTION_VIEW, Button, BUTTON_VIEW, CONTROL_WIDTH, LinkButton, NOTEBAR_STATUS, SIDE_PANEL_SIZE, SidePanel, STACK_ALIGN, STACK_DIRECTION, STACK_GAP, StackView, Text, TextInput } from '@veeam/components';
import { NoteBarSh, PortalSpinner } from '@veeam-vspc/shared/components';
import { useTranslation } from 'react-i18next';

import type { Change, ChangeFilter } from '#/core/api';

import { usePluginApi } from '#/core/api';
import { errorMessage, isOpen } from '#/core/helpers';
import { ChangeCard, TextWrap } from '#/views/components';

const PageSize = 50;

export interface DayPanelProps {
    title: string;
    filter: ChangeFilter;
    /** The days that a scan did not cover well, in words. */
    hint?: string;
    onReviewed: () => void;
    onClose: () => void;
}

/** Everything behind one cell of the dashboard, and the place to say that it was looked at. */
export const DayPanel: React.FC<DayPanelProps> = ({ title, filter, hint, onReviewed, onClose }) => {
    const { t } = useTranslation();
    const api = usePluginApi();
    const [changes, setChanges] = useState<Change[]>();
    const [total, setTotal] = useState(0);
    const [comment, setComment] = useState('');
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');

    const fail = (reason: unknown) => setError(errorMessage(reason, t($ => $.REQUEST_FAILED)));
    const load = useCallback(
        (limit: number) =>
            api.getChanges({ filter, offset: 0, limit }).then(page => {
                setChanges(page.items);
                setTotal(page.paging.total);
            }),
        [api, filter],
    );

    useEffect(() => {
        load(PageSize).catch(fail);
    }, [load]);

    const review = (ids: string[], reviewed: boolean) => {
        setBusy(true);
        setError('');
        api.reviewChanges(ids, reviewed, reviewed ? comment : '')
            .then(() => load(Math.max(PageSize, changes?.length ?? 0)))
            .then(() => {
                setComment('');
                onReviewed();
            })
            .catch(fail)
            .finally(() => setBusy(false));
    };

    const open = (changes ?? []).filter(isOpen);

    return (
        <SidePanel
            title={title}
            size={SIDE_PANEL_SIZE.l}
            loading={busy}
            onRequestClose={onClose}
            actions={[{ text: t($ => $.CLOSE), view: ACTION_VIEW.secondary, onClick: () => onClose() }]}
        >
            <div style={{ width: '100%' }}>
                <StackView
                    direction={STACK_DIRECTION.column}
                    gap={STACK_GAP.m}
                    align={STACK_ALIGN.fill}
                >
                    {error && (
                        <NoteBarSh status={NOTEBAR_STATUS.error}>
                            <TextWrap>{error}</TextWrap>
                        </NoteBarSh>
                    )}
                    {hint && (
                        <NoteBarSh status={NOTEBAR_STATUS.info}>
                            <TextWrap>{hint}</TextWrap>
                        </NoteBarSh>
                    )}
                    {!changes && !error && <PortalSpinner />}
                    {changes?.length === 0 && <Text>{t($ => $.NO_CHANGES)}</Text>}
                    {open.length > 0 && (
                        <StackView
                            gap={STACK_GAP.s}
                            align={STACK_ALIGN.center}
                        >
                            <TextInput
                                value={comment}
                                maxLength={1000}
                                placeholder={t($ => $.COMMENT_OPTIONAL)}
                                onChange={setComment}
                                width={CONTROL_WIDTH.l}
                            />
                            <Button
                                view={BUTTON_VIEW.primary}
                                disabled={busy}
                                onClick={() => review(open.map(change => change.id), true)}
                            >
                                {t($ => $.REVIEW_ALL, { count: open.length })}
                            </Button>
                        </StackView>
                    )}
                    {changes?.map(change => (
                        <ChangeCard
                            key={change.id}
                            change={change}
                            action={
                                change.category === 'Restore' ? undefined : (
                                    <LinkButton
                                        disabled={busy}
                                        onClick={() => review([change.id], isOpen(change))}
                                    >
                                        {isOpen(change) ? t($ => $.MARK_REVIEWED) : t($ => $.UNMARK_REVIEWED)}
                                    </LinkButton>
                                )
                            }
                        />
                    ))}
                    {changes && total > changes.length && (
                        <LinkButton onClick={() => void load(changes.length + PageSize).catch(fail)}>{t($ => $.SHOW_MORE, { count: total - changes.length })}</LinkButton>
                    )}
                </StackView>
            </div>
        </SidePanel>
    );
};
