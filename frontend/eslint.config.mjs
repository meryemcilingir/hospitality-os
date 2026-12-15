import nx from '@nx/eslint-plugin';

/**
 * Workspace-wide lint rules.
 * Module boundaries follow docs/04-frontend/frontend-architecture.md §2:
 *  - scope:guest never imports scope:staff (and vice versa); scope:shared is usable by all.
 *  - type:app -> feature | data-access | ui | util
 *  - type:feature -> data-access | ui | util
 *  - type:data-access -> data-access | util
 *  - type:ui -> ui | util
 *  - type:util -> util
 */
export default [
  ...nx.configs['flat/base'],
  ...nx.configs['flat/typescript'],
  ...nx.configs['flat/javascript'],
  {
    ignores: ['**/dist', '**/out-tsc', '**/.angular', '**/playwright-report', '**/test-results'],
  },
  {
    files: ['**/*.ts', '**/*.tsx', '**/*.js', '**/*.jsx'],
    rules: {
      '@nx/enforce-module-boundaries': [
        'error',
        {
          enforceBuildableLibDependency: true,
          allow: ['^.*/eslint(\\.base)?\\.config\\.[cm]?[jt]s$'],
          depConstraints: [
            { sourceTag: 'scope:staff', onlyDependOnLibsWithTags: ['scope:staff', 'scope:shared'] },
            { sourceTag: 'scope:guest', onlyDependOnLibsWithTags: ['scope:guest', 'scope:shared'] },
            { sourceTag: 'scope:landing', onlyDependOnLibsWithTags: ['scope:landing', 'scope:shared'] },
            { sourceTag: 'scope:admin', onlyDependOnLibsWithTags: ['scope:admin', 'scope:shared'] },
            { sourceTag: 'scope:shared', onlyDependOnLibsWithTags: ['scope:shared'] },
            {
              sourceTag: 'type:app',
              onlyDependOnLibsWithTags: ['type:feature', 'type:data-access', 'type:ui', 'type:util'],
            },
            {
              sourceTag: 'type:feature',
              onlyDependOnLibsWithTags: ['type:feature', 'type:data-access', 'type:ui', 'type:util'],
            },
            { sourceTag: 'type:data-access', onlyDependOnLibsWithTags: ['type:data-access', 'type:util'] },
            { sourceTag: 'type:ui', onlyDependOnLibsWithTags: ['type:ui', 'type:util'] },
            { sourceTag: 'type:util', onlyDependOnLibsWithTags: ['type:util'] },
          ],
        },
      ],
    },
  },
  {
    // ADR-0015: Angular Material is reached only through libs/shared/ui (its eslint config lifts this rule).
    files: ['**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@angular/material', '@angular/material/*'],
              message: 'Import Material building blocks from @hos/shared/ui (ADR-0015).',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['**/*.ts', '**/*.tsx', '**/*.cts', '**/*.mts'],
    rules: {
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/no-non-null-assertion': 'error',
      // ADR-0017: the icon font keeps only icon names written as literals; `IconName` makes the compiler check that,
      // so it must not be cast to (a cast would let a name built at runtime through and render as missing).
      'no-restricted-syntax': [
        'error',
        {
          selector: ":matches(TSAsExpression, TSTypeAssertion) > TSTypeReference[typeName.name='IconName']",
          message: 'Write icon names as literals typed IconName; do not cast to it (ADR-0017).',
        },
      ],
    },
  },
  {
    // Templates: `$any()` would switch off the same checks (IconName and every other input type).
    files: ['**/*.html'],
    rules: { '@angular-eslint/template/no-any': 'error' },
  },
];
