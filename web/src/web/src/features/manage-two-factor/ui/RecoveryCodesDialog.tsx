import { Button, Dialog } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { downloadText, recoveryCodesFileName, recoveryCodesText } from '../lib/recoveryCodesFile';

interface RecoveryCodesDialogProps {
  codes: string[];
  onClose: () => void;
}

const copiedForMs = 2000;

/** Shows new recovery codes once, with Copy, Download and Done; the codes already work when it opens. */
export function RecoveryCodesDialog({ codes, onClose }: RecoveryCodesDialogProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'common']);
  const [copied, setCopied] = useState(false);
  const text = recoveryCodesText(t('codes.fileHeader'), codes);

  const copy = async () => {
    await navigator.clipboard.writeText(text);
    setCopied(true);
    window.setTimeout(() => setCopied(false), copiedForMs);
  };

  return (
    <Dialog closeLabel={t('common:actions.close')} onClose={onClose} open title={t('codes.heading')}>
      <div className="grid gap-5">
        <p className="text-muted">{t('codes.body')}</p>
        <ul
          aria-label={t('codes.listLabel')}
          className="grid grid-cols-2 gap-x-6 gap-y-2 rounded-2xl border border-line bg-surface p-4 font-mono tracking-wider"
        >
          {codes.map((code) => (
            <li key={code}>{code}</li>
          ))}
        </ul>
        <div className="flex flex-wrap items-center gap-3">
          <Button onClick={() => void copy()} variant="secondary">
            {t('codes.copy')}
          </Button>
          <Button onClick={() => downloadText(recoveryCodesFileName, text)} variant="secondary">
            {t('codes.download')}
          </Button>
          <span aria-live="polite" className="text-sm text-muted">
            {copied && t('codes.copied')}
          </span>
        </div>
        <Button className="justify-self-end" onClick={onClose}>
          {t('codes.done')}
        </Button>
      </div>
    </Dialog>
  );
}
