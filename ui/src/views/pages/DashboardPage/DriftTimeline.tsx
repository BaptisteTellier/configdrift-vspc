import React from 'react';
import { designTokens, Text, TEXT_WEIGHT } from '@veeam/components';
import { useTranslation } from 'react-i18next';
import styled from 'styled-components';

import type { Dashboard, DashboardCell, DashboardDay, DashboardRow } from '#/core/api';
import type { Tone } from '#/core/helpers';

import { dataSelectors } from '#/core/constants';
import { barParts, cellState, countOf, dayParts, laneColor, markSize, openOf, toneColor, tones } from '#/core/helpers';
import { ToneMark } from '#/views/components';

import { ScanMark } from './ScanMark';

const ChartHeight = 84;
/** With more days than this there is room for one mark in a day. */
const RoomyDays = 14;

const Scroll = styled.div`
    width: 100%;
    overflow-x: auto;
`;

const Table = styled.table`
    width: 100%;
    border-collapse: collapse;

    th,
    td {
        padding: 6px 8px;
        text-align: left;
        white-space: nowrap;
        font-weight: normal;
    }

    thead th {
        vertical-align: bottom;
    }

    tbody td,
    tbody th,
    thead tr {
        border-bottom: 1px solid ${designTokens.colorStrokeDefaultDefault.getVar()};
    }

    .day {
        min-width: 22px;
        padding: 0;
        text-align: center;
    }

    .today {
        background: rgba(0, 111, 186, 0.06);
    }

    .risky {
        box-shadow: inset 4px 0 0 ${toneColor.risky};
    }
`;

const DayButton = styled.button`
    position: relative;
    display: flex;
    align-items: center;
    justify-content: center;
    width: 100%;
    padding: 0;
    border: 0;
    border-radius: 4px;
    background: transparent;
    color: inherit;
    font: inherit;
    cursor: pointer;

    &:hover,
    &:focus-visible {
        background: rgba(0, 111, 186, 0.12);
    }
`;

const Column = styled(DayButton)`
    flex-direction: column;
    justify-content: flex-end;
    height: ${ChartHeight + 60}px;
    padding-bottom: 4px;
`;

const Lane = styled(DayButton)<{ $line: 'solid' | 'dotted' | 'none' }>`
    height: 46px;

    &::before {
        content: '';
        position: absolute;
        top: 22px;
        right: 0;
        left: 0;
        border-top: 2px ${({ $line }) => ($line === 'dotted' ? 'dotted' : 'solid')} ${laneColor};
        opacity: ${({ $line }) => ($line === 'none' ? 0 : $line === 'dotted' ? 0.9 : 0.45)};
    }
`;

const Marks = styled.span`
    position: relative;
    display: inline-flex;
    align-items: center;
    gap: 3px;
`;

const Legend = styled.div`
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px 18px;

    > span {
        display: inline-flex;
        align-items: center;
        gap: 6px;
    }
`;

const Red = styled.span`
    color: ${toneColor.risky};
    font-weight: 600;
`;

export interface DriftTimelineProps {
    dashboard: Dashboard;
    onOpen: (row: DashboardRow, cell: DashboardCell) => void;
    /** All servers on one day. */
    onOpenDay: (day: string) => void;
}

/** The period as time: the whole fleet for each day, and under it a line for each backup server that carries what changed. */
export const DriftTimeline: React.FC<DriftTimelineProps> = ({ dashboard, onOpen, onOpenDay }) => {
    const { t } = useTranslation();
    const roomy = dashboard.days.length <= RoomyDays;
    const highest = Math.max(1, ...dashboard.perDay.map(day => day.risky + day.jobs + day.servers + day.restores));
    const words = (tone: Tone, count: number) =>
        ({
            risky: t($ => $.COUNT_RISKY, { count }),
            job: t($ => $.COUNT_JOBS, { count }),
            server: t($ => $.COUNT_SERVERS, { count }),
            restore: t($ => $.COUNT_RESTORES, { count }),
        })[tone];
    const wordsOf = (day: DashboardCell | DashboardDay) =>
        tones
            .filter(tone => countOf(day, tone) > 0)
            .map(tone => words(tone, countOf(day, tone)))
            .join(', ');
    const describe = (cell: DashboardCell) =>
        ({
            changes: [wordsOf(cell), cell.unreviewed > 0 && t($ => $.TO_REVIEW, { count: cell.unreviewed })].filter(Boolean).join(', '),
            quiet: t($ => $.DAY_QUIET),
            failed: t($ => $.DAY_FAILED),
            unknown: t($ => $.DAY_UNKNOWN),
        })[cellState(cell)];

    const marks = (cell: DashboardCell) => {
        const present = tones.filter(tone => countOf(cell, tone) > 0);
        // The first tone is the most important one, and something open comes before something reviewed.
        const shown = roomy ? present : [...present].sort((a, b) => Number(openOf(cell, b) > 0) - Number(openOf(cell, a) > 0)).slice(0, 1);
        return shown.map(tone => (
            <ToneMark
                key={tone}
                tone={tone}
                hollow={tone !== 'restore' && openOf(cell, tone) === 0}
                size={markSize(countOf(cell, tone))}
            />
        ));
    };

    const attention = (row: DashboardRow) => {
        const risky = row.cells.reduce((sum, cell) => sum + cell.riskyUnreviewed, 0);
        const other = row.cells.reduce((sum, cell) => sum + cell.unreviewed, 0) - risky;
        const failed = row.cells.filter(cell => cellState(cell) === 'failed');
        return (
            <>
                {risky > 0 && (
                    <div>
                        <Red>{t($ => $.ROW_RISKY, { count: risky })}</Red>
                    </div>
                )}
                {other > 0 && (
                    <div>
                        <Text>{risky > 0 ? t($ => $.ROW_OTHER, { count: other }) : t($ => $.ROW_TO_REVIEW, { count: other })}</Text>
                    </div>
                )}
                {failed.length > 0 && (
                    <div>
                        <Text>{`${t($ => $.SCAN_FAILED_ON)} ${failed.length === 1 ? dayParts(failed[0].day).date : t($ => $.NUMBER_OF_DAYS, { count: failed.length })}`}</Text>
                    </div>
                )}
                {risky === 0 && other === 0 && failed.length === 0 && <Text>-</Text>}
            </>
        );
    };

    return (
        <>
            <Scroll>
                <Table
                    aria-label={t($ => $.DASHBOARD)}
                    data-selector-id={dataSelectors.dashboard.timeline}
                >
                    <thead>
                        <tr>
                            <th
                                scope='col'
                                style={{ width: 190 }}
                            >
                                <Text weight={TEXT_WEIGHT.semiBold}>{t($ => $.BACKUP_SERVER)}</Text>
                            </th>
                            {dashboard.perDay.map(day => (
                                <th
                                    key={day.day}
                                    scope='col'
                                    className={day.day === dashboard.today ? 'day today' : 'day'}
                                >
                                    <Column
                                        type='button'
                                        data-selector-id={dataSelectors.dashboard.day}
                                        title={wordsOf(day) || t($ => $.DAY_QUIET)}
                                        aria-label={t($ => $.ALL_SERVERS_ON, { day: day.day, changes: wordsOf(day) || t($ => $.DAY_QUIET) })}
                                        onClick={() => onOpenDay(day.day)}
                                    >
                                        {day.riskyUnreviewed > 0 && (
                                            <Marks style={{ gap: 2 }}>
                                                <ToneMark
                                                    tone='risky'
                                                    size={11}
                                                />
                                                {roomy && <Red>{day.riskyUnreviewed}</Red>}
                                            </Marks>
                                        )}
                                        <svg
                                            width={roomy ? 20 : 12}
                                            height={ChartHeight}
                                            aria-hidden
                                        >
                                            {barParts(day, highest, ChartHeight).map(part => (
                                                <rect
                                                    key={part.tone}
                                                    data-part={part.tone}
                                                    x={0}
                                                    y={part.y}
                                                    width='100%'
                                                    height={part.height}
                                                    rx={1}
                                                    fill={toneColor[part.tone]}
                                                />
                                            ))}
                                        </svg>
                                        {roomy ? (
                                            <>
                                                <Text>{dayParts(day.day).weekday}</Text>
                                                <Text weight={TEXT_WEIGHT.semiBold}>{dayParts(day.day).date}</Text>
                                            </>
                                        ) : (
                                            <Text weight={TEXT_WEIGHT.semiBold}>{`${Number(day.day.slice(8))}`}</Text>
                                        )}
                                    </Column>
                                </th>
                            ))}
                            <th
                                scope='col'
                                style={{ width: 150 }}
                            >
                                <Text weight={TEXT_WEIGHT.semiBold}>{t($ => $.NEEDS_ATTENTION)}</Text>
                            </th>
                        </tr>
                    </thead>
                    <tbody>
                        {dashboard.rows.map(row => (
                            <tr key={row.serverUid}>
                                <th
                                    scope='row'
                                    className={row.cells.some(cell => cell.riskyUnreviewed > 0) ? 'risky' : undefined}
                                    style={{ paddingLeft: 14 }}
                                >
                                    <div>
                                        <Text weight={TEXT_WEIGHT.semiBold}>{row.serverName}</Text>
                                    </div>
                                    <Text>{row.companyName || '-'}</Text>
                                </th>
                                {row.cells.map(cell => {
                                    const state = cellState(cell);
                                    return (
                                        <td
                                            key={cell.day}
                                            className={cell.day === dashboard.today ? 'day today' : 'day'}
                                        >
                                            <Lane
                                                type='button'
                                                $line={state === 'failed' ? 'none' : cell.scans === 0 ? 'dotted' : 'solid'}
                                                data-selector-id={dataSelectors.dashboard.cell}
                                                data-state={state}
                                                title={describe(cell)}
                                                aria-label={`${row.serverName}, ${cell.day}: ${describe(cell)}`}
                                                onClick={() => onOpen(row, cell)}
                                            >
                                                {state === 'changes' && <Marks>{marks(cell)}</Marks>}
                                                {state === 'failed' && <ScanMark state='failed' />}
                                            </Lane>
                                        </td>
                                    );
                                })}
                                <td>{attention(row)}</td>
                            </tr>
                        ))}
                    </tbody>
                </Table>
            </Scroll>
            <Legend>
                {tones.map(tone => (
                    <span key={tone}>
                        <ToneMark tone={tone} />
                        <Text>{{ risky: t($ => $.LEGEND_RISKY), job: t($ => $.LEGEND_JOB), server: t($ => $.LEGEND_SERVER), restore: t($ => $.LEGEND_RESTORE) }[tone]}</Text>
                    </span>
                ))}
                <span>
                    <ToneMark
                        tone='job'
                        hollow
                    />
                    <Text>{t($ => $.LEGEND_HOLLOW)}</Text>
                </span>
                <Text>{t($ => $.LEGEND_SIZE)}</Text>
                <span>
                    <ScanMark state='failed' />
                    <Text>{t($ => $.SCAN_FAILED_ON)}</Text>
                </span>
                <span>
                    <ScanMark state='unknown' />
                    <Text>{t($ => $.NOT_SCANNED)}</Text>
                </span>
                <Text>{t($ => $.CLICK_A_DAY)}</Text>
            </Legend>
        </>
    );
};
