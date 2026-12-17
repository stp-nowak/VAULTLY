import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Button, Select, StatusNotice, Switch } from '@vaultly/ui';
import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';

import {
  transactionQueryKeys,
  transactionRoutes,
  useCategoryOptions,
  type CategoryChange,
  type Transaction,
} from '@/domain/transaction';
import { sendJson } from '@/shared/api';

interface CategoryFormProps {
  onDone: () => void;
  transaction: Transaction;
}

export function CategoryForm({ onDone, transaction }: CategoryFormProps) {
  const { t } = useTranslation(['features/transaction/categorize', 'domain/transaction', 'common']);
  const queryClient = useQueryClient();
  const categoryLabelId = useId();
  const applyLabelId = useId();
  const applyHintId = useId();
  const options = useCategoryOptions();
  const [category, setCategory] = useState(transaction.category);
  const [applyToCounterparty, setApplyToCounterparty] = useState(false);

  const mutation = useMutation({
    mutationFn: (change: CategoryChange) => sendJson<null>(transactionRoutes.category(transaction.id), 'PUT', change),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: transactionQueryKeys.all });
      onDone();
    },
  });

  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    mutation.mutate({ applyToCounterparty, category });
  };

  return (
    <form aria-label={t('heading')} className="grid gap-4" onSubmit={submit}>
      <div className="grid gap-1.5">
        <span className="text-xs font-bold tracking-label text-muted uppercase" id={categoryLabelId}>
          {t('domain/transaction:fields.category')}
        </span>
        <Select
          aria-labelledby={categoryLabelId}
          disabled={mutation.isPending}
          onValueChange={setCategory}
          options={options}
          value={category}
        />
      </div>
      <div className="flex items-center justify-between gap-4">
        <div className="min-w-0">
          <p id={applyLabelId}>{t('applyToAll', { description: transaction.description })}</p>
          <p className="text-sm text-muted" id={applyHintId}>
            {t('applyToAllHint')}
          </p>
        </div>
        <Switch
          aria-describedby={applyHintId}
          aria-labelledby={applyLabelId}
          checked={applyToCounterparty}
          disabled={mutation.isPending}
          onCheckedChange={setApplyToCounterparty}
        />
      </div>
      {mutation.isError && <StatusNotice tone="error">{t('failed')}</StatusNotice>}
      <div className="flex flex-wrap gap-3">
        <Button disabled={mutation.isPending} type="submit">
          {mutation.isPending ? t('common:actions.saving') : t('common:actions.save')}
        </Button>
        <Button disabled={mutation.isPending} onClick={onDone} variant="ghost">
          {t('common:actions.cancel')}
        </Button>
      </div>
    </form>
  );
}
