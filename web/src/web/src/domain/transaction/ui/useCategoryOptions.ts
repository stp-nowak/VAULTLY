import type { SelectOption } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { transactionCategories } from '../model/categories';
import type { TransactionCategory } from '../model/types';

/** The categories with their names, for a select. */
export function useCategoryOptions(): SelectOption<TransactionCategory>[] {
  const { t } = useTranslation('domain/transaction');

  return transactionCategories.map((category) => ({ label: t(`categories.${category}`), value: category }));
}
