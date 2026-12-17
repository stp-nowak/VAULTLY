import { Button, Dialog } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import type { Transaction } from '@/domain/transaction';

import { CategoryForm } from './CategoryForm';

interface CategoryButtonProps {
  className?: string;
  transaction: Transaction;
}

/** Shows a transaction's category and opens a dialog for changing it. */
export function CategoryButton({ className, transaction }: CategoryButtonProps) {
  const { t } = useTranslation(['features/transaction/categorize', 'domain/transaction', 'common']);
  const [isOpen, setIsOpen] = useState(false);
  const category = t(`domain/transaction:categories.${transaction.category}`);

  return (
    <>
      <Button
        aria-label={t('open', { category, description: transaction.description })}
        className={className}
        onClick={() => setIsOpen(true)}
        variant="ghost"
      >
        {category}
      </Button>
      <Dialog
        closeLabel={t('common:actions.close')}
        onClose={() => setIsOpen(false)}
        open={isOpen}
        title={t('heading')}
      >
        <CategoryForm onDone={() => setIsOpen(false)} transaction={transaction} />
      </Dialog>
    </>
  );
}
