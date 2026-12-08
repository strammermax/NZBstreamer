import { lazy } from 'react'
import { type RouteObject } from 'react-router'
import MainLayout from '@/layouts/MainLayout.tsx'
import AuthLayout from '@/layouts/AuthLayout.tsx'

const Spots = lazy(() => import('@/views/spots'))
const Detail = lazy(() => import('@/views/detail'))
const OudScherm = lazy(() => import('@/views/oud'))
const Nzb = lazy(() => import('@/views/nzb'))
const Downloaded = lazy(() => import('@/views/downloads'))
const Meldingen = lazy(() => import('@/views/meldingen'))
const Wensen = lazy(() => import('@/views/wensen'))
const Titel = lazy(() => import('@/views/titel'))
const Speler = lazy(() => import('@/views/speler'))
const Gebruikers = lazy(() => import('@/views/gebruikers'))
const NZBstreamer = lazy(() => import('@/views/nzbstreamer'))

// Dashboards
const DashboardControl = lazy(() => import('@/views/dashboards/control-center'))
const DashboardMarketing = lazy(() => import('@/views/dashboards/marketing'))
const DashboardProjectManagement = lazy(() => import('@/views/dashboards/project-management'))
const DashboardSubscription = lazy(() => import('@/views/dashboards/subscription'))

// user profile
const UserProfile = lazy(() => import('@/views/user-profile'))

//auth pages
const Login = lazy(() => import('@/views/auth/login'))
const Register = lazy(() => import('@/views/auth/register'))
const ForgotPassword = lazy(() => import('@/views/auth/forgot-password'))
const LockScreen = lazy(() => import('@/views/auth/lockscreen'))
const TwoFactor = lazy(() => import('@/views/auth/two-factor'))

// landing Page
const LandingPage = lazy(() => import('@/views/landing'))

// icons
const SystemIcons = lazy(() => import('@/views/icons/system'))
const FontAwesomeIcons = lazy(() => import('@/views/icons/font-awesome'))
const SmartAdminIcons = lazy(() => import('@/views/icons/smart-admin'))

// tables pages
const BasicTables = lazy(() => import('@/views/tables/basic'))
const TableStyleGenerator = lazy(() => import('@/views/tables/style-generator'))

// TanStack Tables
const TableWithSearch = lazy(() => import('@/views/tanstack-tables/search'))
const TableWithFilters = lazy(() => import('@/views/tanstack-tables/filters'))
const TableSorting = lazy(() => import('@/views/tanstack-tables/sorting'))
const TableWithCheckboxSelect = lazy(() => import('@/views/tanstack-tables/checkbox-select'))
const TableWithDeleteButton = lazy(() => import('@/views/tanstack-tables/delete-buttons'))

//other pages
const Page404 = lazy(() => import('@/views/other-pages/404'))
const BlankPage = lazy(() => import('@/views/other-pages/blank-page'))

const Page404Alt = lazy(() => import('@/views/error/404-2'))
const Page500 = lazy(() => import('@/views/error/500'))

const authPages: RouteObject[] = [
  {
    element: <AuthLayout />,
    children: [
      { path: '/auth/login', element: <Login /> },
      { path: '/auth/register', element: <Register /> },
      { path: '/auth/forgot-password', element: <ForgotPassword /> },
      { path: '/auth/two-factor', element: <TwoFactor /> },
      { path: '/auth/lockscreen', element: <LockScreen /> },
    ],
  },
]

const appPages: RouteObject[] = [
  {
    element: <MainLayout />,
    children: [
      { path: '/', element: <Spots /> },
      { path: '/spot-toevoegen', element: <NZBstreamer /> },
      { path: '/detail/:id', element: <Detail /> },
      { path: '/afspelen/:id', element: <Speler /> },
      { path: '/gebruikers', element: <Gebruikers /> },
      { path: '/nzb/:id', element: <Nzb /> },
      { path: '/downloads', element: <Downloaded /> },
      { path: '/meldingen', element: <Meldingen /> },
      { path: '/wensen', element: <Wensen /> },
      { path: '/titel/:soort/:id', element: <Titel /> },
      ...['/instellingen', '/plugins', '/plugins/:id', '/bibliotheek', '/status'].map((path) => ({ path, element: <OudScherm /> })),
      { path: '/dashboards/control-center', element: <DashboardControl /> },
      { path: '/dashboards/marketing', element: <DashboardMarketing /> },
      { path: '/dashboards/project-management', element: <DashboardProjectManagement /> },
      { path: '/dashboards/subscription', element: <DashboardSubscription /> },
      { path: '/user-profile', element: <UserProfile /> },
      { path: '/404', element: <Page404 /> },
      { path: '/blank-page', element: <BlankPage /> },

      { path: '/tables/basic', element: <BasicTables /> },
      { path: '/tables/style-generator', element: <TableStyleGenerator /> },
      { path: '/tanstack-tables/search', element: <TableWithSearch /> },
      { path: '/tanstack-tables/filters', element: <TableWithFilters /> },
      { path: '/tanstack-tables/sorting', element: <TableSorting /> },
      { path: '/tanstack-tables/checkbox-select', element: <TableWithCheckboxSelect /> },
      { path: '/tanstack-tables/delete-buttons', element: <TableWithDeleteButton /> },
      { path: '/icons/system', element: <SystemIcons /> },
      { path: '/icons/font-awesome', element: <FontAwesomeIcons /> },
      { path: '/icons/smart-admin', element: <SmartAdminIcons /> },
    ],
  },
]

const otherPages: RouteObject[] = [
  { path: '/speler/:id', element: <Speler los /> },
  { path: '/error/404-2', element: <Page404Alt /> },
  { path: '/error/500', element: <Page500 /> },
  { path: '/landing', element: <LandingPage /> },
]

export const routes: RouteObject[] = [...appPages, ...authPages, ...otherPages]
