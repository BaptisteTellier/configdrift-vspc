import React from 'react';
import { Combobox, CONTROL_WIDTH, createSearchableControl, FieldLayout, STACK_ALIGN, STACK_GAP, StackView } from '@veeam/components';
import { useTranslation } from 'react-i18next';

import type { DriftServer } from '#/core/api';

import { tenantsOf } from '#/core/helpers';

export interface ServerChoice {
    companyUid?: string;
    serverUid?: string;
}

export interface ServerPickerProps {
    servers: DriftServer[];
    value: ServerChoice;
    onChange: (value: ServerChoice) => void;
}

/** A tenant, and one of its backup servers. Another tenant takes the choice of the server back. */
export const ServerPicker: React.FC<ServerPickerProps> = ({ servers, value, onChange }) => {
    const { t } = useTranslation();

    return (
        <StackView
            gap={STACK_GAP.m}
            align={STACK_ALIGN.end}
        >
            <FieldLayout label={t($ => $.TENANT)}>
                <Combobox
                    data={tenantsOf(servers, t($ => $.NO_COMPANY))}
                    valueGetter={tenant => tenant.uid}
                    textGetter={tenant => tenant.name}
                    value={value.companyUid}
                    placeholder={t($ => $.ALL_TENANTS)}
                    controlRenderer={createSearchableControl()}
                    onChange={companyUid => onChange({ companyUid })}
                    width={CONTROL_WIDTH.m}
                />
            </FieldLayout>
            <FieldLayout label={t($ => $.BACKUP_SERVER)}>
                <Combobox
                    data={servers.filter(server => !value.companyUid || server.companyUid === value.companyUid)}
                    valueGetter={server => server.uid}
                    textGetter={server => server.name}
                    value={value.serverUid}
                    placeholder={t($ => $.ALL_SERVERS)}
                    controlRenderer={createSearchableControl()}
                    onChange={serverUid => onChange({ ...value, serverUid })}
                    width={CONTROL_WIDTH.m}
                />
            </FieldLayout>
        </StackView>
    );
};
