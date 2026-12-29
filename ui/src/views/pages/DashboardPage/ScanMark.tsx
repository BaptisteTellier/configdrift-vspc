import React from 'react';
import styled from 'styled-components';

import { laneColor } from '#/core/helpers';

const Failed = styled.span`
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 22px;
    height: 16px;
    box-sizing: border-box;
    border: 1px solid ${laneColor};
    border-radius: 3px;
    background: repeating-linear-gradient(135deg, transparent 0 3px, rgba(91, 107, 123, 0.35) 3px 4px);
`;

const Unknown = styled.span`
    display: inline-block;
    width: 22px;
    border-top: 2px dotted ${laneColor};
`;

/** A day on which no scan worked, or on which there was none. Neither looks like a day without a change. */
export const ScanMark: React.FC<{ state: 'failed' | 'unknown' }> = ({ state }) =>
    state === 'unknown' ? (
        <Unknown
            aria-hidden
            data-scan='unknown'
        />
    ) : (
        <Failed
            aria-hidden
            data-scan='failed'
        >
            <svg
                width='8'
                height='8'
                viewBox='0 0 8 8'
                stroke='currentColor'
                strokeWidth='1.8'
            >
                <path d='M1 1 L7 7 M7 1 L1 7' />
            </svg>
        </Failed>
    );
