import js from '@eslint/js'
import globals from 'globals'
import reactHooks from 'eslint-plugin-react-hooks'
import reactRefresh from 'eslint-plugin-react-refresh'
import tseslint from 'typescript-eslint'
import { globalIgnores } from 'eslint/config'

export default tseslint.config([
  globalIgnores([
    'dist',
    'src/views/dashboards/**',
    'src/views/user-profile/**',
    'src/views/icons/**',
    'src/views/tables/**',
    'src/views/tanstack-tables/**',
    'src/views/landing/**',
    'src/views/auth/forgot-password/**',
    'src/views/auth/lockscreen/**',
    'src/views/auth/two-factor/**',
    'src/views/error/**',
    'src/views/other-pages/blank-page/**',
  ]),
  {
    files: ['**/*.{ts,tsx}'],
    extends: [
      js.configs.recommended,
      ...tseslint.configs.recommendedTypeChecked,
      reactHooks.configs['recommended-latest'],
      reactRefresh.configs.vite,
    ],
    languageOptions: {
      ecmaVersion: 2020,
      globals: globals.browser,
      parserOptions: { projectService: true, tsconfigRootDir: import.meta.dirname },
    },
    rules: {
      'react/no-unescaped-entities': 'off',
      'react-refresh/only-export-components': 'off',
      'no-empty': ['error', { allowEmptyCatch: true }],
    },
  },
])
