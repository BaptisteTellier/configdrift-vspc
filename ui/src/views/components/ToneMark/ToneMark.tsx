import React from 'react';

import type { Tone } from '#/core/helpers';

import { toneColor } from '#/core/helpers';

export interface ToneMarkProps {
    tone: Tone;
    /** An outline: it was looked at. */
    hollow?: boolean;
    /** The height in pixels. */
    size?: number;
}

/** The shapes in a box of 16 by 16. Each type has its own, so that no meaning hangs on the color. */
const shapes: Record<Tone, React.ReactElement> = {
    risky: <path d='M8 2 L15 14 L1 14 Z' />,
    job: <circle cx='8' cy='8' r='6' />,
    server: <path d='M8 1.5 L14.5 8 L8 14.5 L1.5 8 Z' />,
    restore: <rect x='5' y='2' width='6' height='12' rx='3' />,
};

export const ToneMark: React.FC<ToneMarkProps> = ({ tone, hollow = false, size = 14 }) => (
    <svg
        width={size}
        height={size}
        viewBox='0 0 16 16'
        data-tone={tone}
        data-hollow={hollow}
        aria-hidden
        style={{ flexShrink: 0, display: 'block' }}
        fill={hollow ? 'none' : toneColor[tone]}
        stroke={toneColor[tone]}
        strokeWidth={hollow ? 2 : 1}
        strokeLinejoin='round'
    >
        {shapes[tone]}
    </svg>
);
