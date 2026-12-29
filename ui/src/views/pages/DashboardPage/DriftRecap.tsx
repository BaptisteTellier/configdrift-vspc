import React from 'react';
import { designTokens, Text, TEXT_SIZE, TEXT_WEIGHT } from '@veeam/components';
import { useTranslation } from 'react-i18next';
import styled from 'styled-components';

import type { Dashboard } from '#/core/api';

import { dataSelectors } from '#/core/constants';
import { dayParts, toneColor } from '#/core/helpers';
import { TextWrap, ToneMark } from '#/views/components';

import { ScanMark } from './ScanMark';

const Cards = styled.div`
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto auto minmax(180px, 0.45fr);
    gap: ${designTokens.spacingS8.getVar()};
    margin-bottom: ${designTokens.spacingS8.getVar()};

    @media (max-width: 900px) {
        grid-template-columns: 1fr 1fr;
    }
`;

const Card = styled.div<{ $alert?: boolean }>`
    display: flex;
    flex-direction: column;
    justify-content: center;
    gap: 6px;
    box-sizing: border-box;
    min-height: 104px;
    padding: 12px 16px;
    border-left: 4px solid ${({ $alert }) => ($alert ? toneColor.risky : 'transparent')};
    border-radius: ${designTokens.widgetBorderRadius.getVar()};
    background-color: ${designTokens.colorBackgroundDefaultTertiary.getVar()};
`;

const Chips = styled.div`
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px;
`;

const Chip = styled.button`
    display: inline-flex;
    align-items: center;
    gap: 6px;
    padding: 3px 10px;
    border: 1px solid ${designTokens.colorStrokeDefaultDefault.getVar()};
    border-radius: 14px;
    background: transparent;
    color: inherit;
    font: inherit;
    cursor: pointer;

    &:hover,
    &:focus-visible {
        border-color: ${toneColor.risky};
    }
`;

const Line = styled.div`
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 24px;
`;

export interface DriftRecapProps {
    dashboard: Dashboard;
    onOpen: (server: { serverUid: string; serverName: string }, day: string) => void;
}

/** What to look at first: the risky days that nobody reviewed, the numbers of the period, and the days without a scan. */
export const DriftRecap: React.FC<DriftRecapProps> = ({ dashboard, onOpen }) => {
    const { t } = useTranslation();
    const { totals, attention, attentionDays, attentionServers, gaps, gapServers } = dashboard;
    const numbers: [string, number][] = [
        [t($ => $.RISKY_CHANGES), totals.risky],
        [t($ => $.JOB_CHANGES), totals.jobs],
        [t($ => $.SERVER_CHANGES), totals.servers],
        [t($ => $.RESTORES), totals.restores],
    ];
    const namedServers = new Set(gaps.map(gap => gap.serverUid)).size;

    return (
        <Cards data-selector-id={dataSelectors.dashboard.recap}>
            <Card $alert={attentionDays > 0}>
                <Text
                    size={TEXT_SIZE.l}
                    weight={TEXT_WEIGHT.semiBold}
                >
                    {attentionDays > 0 ? t($ => $.RISKY_TO_REVIEW, { count: totals.riskyUnreviewed, servers: attentionServers }) : t($ => $.NOTHING_RISKY)}
                </Text>
                {attentionDays > 0 && (
                    <Chips>
                        {attention.map(item => (
                            <Chip
                                key={`${item.serverUid} ${item.day}`}
                                type='button'
                                title={item.companyName}
                                onClick={() => onOpen(item, item.day)}
                            >
                                <ToneMark
                                    tone='risky'
                                    size={12}
                                />
                                <Text weight={TEXT_WEIGHT.semiBold}>{item.serverName}</Text>
                                <Text>{`${dayParts(item.day).weekday} ${dayParts(item.day).date}`}</Text>
                                {item.count > 1 && <Text>{`(${item.count})`}</Text>}
                            </Chip>
                        ))}
                        {attentionDays > attention.length && <Text>{t($ => $.AND_MORE, { count: attentionDays - attention.length })}</Text>}
                    </Chips>
                )}
            </Card>
            <Card>
                <Text
                    size={TEXT_SIZE.xl}
                    weight={TEXT_WEIGHT.semiBold}
                >
                    {`${totals.unreviewed}`}
                </Text>
                <Text>{t($ => $.CHANGES_TO_REVIEW)}</Text>
            </Card>
            <Card>
                {numbers.map(([label, count]) => (
                    <Line key={label}>
                        <Text>{label}</Text>
                        <Text weight={TEXT_WEIGHT.semiBold}>{`${count}`}</Text>
                    </Line>
                ))}
            </Card>
            <Card>
                {gaps.length === 0 && <TextWrap>{t($ => $.NO_SCAN_GAPS)}</TextWrap>}
                {gaps.map(gap => (
                    <Chips key={`${gap.serverUid} ${gap.failed}`}>
                        <ScanMark state={gap.failed ? 'failed' : 'unknown'} />
                        <Text weight={TEXT_WEIGHT.semiBold}>{gap.failed ? t($ => $.SCAN_FAILED_ON) : t($ => $.NOT_SCANNED)}</Text>
                        <Text>{`${gap.serverName}, ${gap.days === 1 ? dayParts(gap.lastDay).date : t($ => $.NUMBER_OF_DAYS, { count: gap.days })}`}</Text>
                    </Chips>
                ))}
                {gapServers > namedServers && <Text>{t($ => $.AND_MORE, { count: gapServers - namedServers })}</Text>}
            </Card>
        </Cards>
    );
};
