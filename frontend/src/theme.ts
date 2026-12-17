import type { ThemeConfig } from 'antd';

// Taza palette and roles: docs/05-ui-screens.md §1.
export const palette = {
  primary: '#191D23',
  accent: '#57707A',
  secondary: '#7B919C',
  surface: '#989DAA',
  muted: '#C5BAC4',
  background: '#DEDCDC',
  card: '#FFFFFF',
  success: '#4F7A5F',
  warning: '#A8803A',
  danger: '#A6474A',
} as const;

export const tazaTheme: ThemeConfig = {
  token: {
    colorPrimary: palette.primary,
    colorInfo: palette.accent,
    colorSuccess: palette.success,
    colorWarning: palette.warning,
    colorError: palette.danger,
    colorLink: palette.accent,
    colorTextBase: palette.primary,
    colorBgLayout: palette.background,
    colorBgContainer: palette.card,
    colorBorder: palette.surface,
    colorBorderSecondary: '#E6E4E4',
    colorSplit: '#E6E4E4',
    controlOutline: 'rgba(87, 112, 122, 0.25)',
    fontFamily: 'var(--taza-font)',
    fontSize: 14,
    fontSizeHeading1: 30,
    fontSizeHeading2: 24,
    fontSizeHeading3: 20,
    borderRadius: 8,
    controlHeightLG: 44,
  },
  components: {
    Layout: {
      siderBg: palette.primary,
      headerBg: palette.card,
      bodyBg: palette.background,
    },
    Menu: {
      darkItemBg: palette.primary,
      darkSubMenuItemBg: palette.primary,
      darkItemSelectedBg: palette.accent,
      darkItemColor: '#C9CED4',
      darkItemHoverColor: '#FFFFFF',
      itemSelectedBg: palette.muted,
      itemSelectedColor: palette.primary,
    },
    Input: {
      activeBorderColor: palette.accent,
      hoverBorderColor: palette.secondary,
    },
    Card: {
      boxShadowTertiary: '0 1px 3px rgba(25, 29, 35, 0.08)',
    },
    Table: {
      headerBg: '#F2F1F1',
      rowSelectedBg: '#EDE8EC',
      rowSelectedHoverBg: '#E5DEE4',
    },
  },
};
