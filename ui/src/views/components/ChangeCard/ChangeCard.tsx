import React from 'react';
import { designTokens, STACK_ALIGN, STACK_DIRECTION, STACK_GAP, StackView, Text, TEXT_WEIGHT } from '@veeam/components';
import { useTranslation } from 'react-i18next';
import styled from 'styled-components';

import type { Change, CompareItem, FieldChange } from '#/core/api';
import type { Tone } from '#/core/helpers';

import { dataSelectors } from '#/core/constants';
import { toneColor, toneOf } from '#/core/helpers';

import { DataTable } from '../DataTable';
import { GridDateColumn } from '../GridDateColumn';
import { TextWrap } from '../StyledComponents';

const Card = styled.div<{ $tone: Tone }>`
    width: 100%;
    box-sizing: border-box;
    padding: ${designTokens.spacingS8.getVar()} ${designTokens.spacingS8.getVar()} ${designTokens.spacingS8.getVar()} 14px;
    border: 1px solid ${designTokens.colorStrokeDefaultDefault.getVar()};
    border-left: 5px solid ${({ $tone }) => toneColor[$tone]};
    border-radius: 4px;
`;

const Risk = styled.span`
    color: ${toneColor.risky};
    font-weight: 600;
`;

export interface ChangeCardProps {
    change: CompareItem & Partial<Change>;
    /** Beside the title, such as a check box or a button. */
    action?: React.ReactNode;
    showServer?: boolean;
}

/** One change: what it is about, why it is risky, and each setting before and after. */
export const ChangeCard: React.FC<ChangeCardProps> = ({ change, action, showServer = false }) => {
    const { t } = useTranslation();
    const actions = { Added: t($ => $.ACTION_ADDED), Removed: t($ => $.ACTION_REMOVED), Changed: t($ => $.ACTION_CHANGED), Restored: '' };
    const value = (field: FieldChange, side: 'before' | 'after'): string => ({ true: t($ => $.YES), false: t($ => $.NO) })[field[side] ?? ''] ?? field[side] ?? (field.operation === 'Changed' ? t($ => $.NOT_SET) : '-');

    return (
        <Card
            $tone={toneOf(change)}
            data-selector-id={dataSelectors.changes.card}
        >
            <StackView
                direction={STACK_DIRECTION.column}
                gap={STACK_GAP.s}
                align={STACK_ALIGN.fill}
            >
                <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12 }}>
                    <TextWrap weight={TEXT_WEIGHT.semiBold}>{[change.category === 'Restore' ? '' : change.kind, change.objectName, actions[change.action]].filter(Boolean).join(' ')}</TextWrap>
                    {action}
                </div>
                {change.reasons.map(reason => (
                    <Risk key={reason}>{reason}</Risk>
                ))}
                {change.occurredAt && (
                    <StackView
                        gap={STACK_GAP.s}
                        align={STACK_ALIGN.center}
                    >
                        {change.notBefore && (
                            <>
                                <Text>{t($ => $.BETWEEN)}</Text>
                                <GridDateColumn value={change.notBefore} />
                                <Text>{t($ => $.AND)}</Text>
                            </>
                        )}
                        <GridDateColumn value={change.occurredAt} />
                        {change.initiatedBy && <Text>{t($ => $.BY_USER, { user: change.initiatedBy })}</Text>}
                        {change.result && <Text>{change.result}</Text>}
                    </StackView>
                )}
                {showServer && <TextWrap>{[change.serverName, change.companyName].filter(Boolean).join(', ')}</TextWrap>}
                {change.fields.length > 0 && (
                    <DataTable
                        label={t($ => $.SETTINGS_CHANGED)}
                        columns={[t($ => $.SETTING), t($ => $.BEFORE), t($ => $.AFTER)].map(title => ({ title, numeric: false }))}
                        rows={change.fields.map(field => [field.label, value(field, 'before'), value(field, 'after')])}
                    />
                )}
                {change.fieldCount > change.fields.length && <Text>{t($ => $.MORE_FIELDS, { count: change.fieldCount - change.fields.length })}</Text>}
                {change.reviewedAt && (
                    <TextWrap>
                        {[t($ => $.REVIEWED_BY, { user: change.reviewedBy ?? '' }), change.reviewComment].filter(Boolean).join(' ')}
                    </TextWrap>
                )}
            </StackView>
        </Card>
    );
};
