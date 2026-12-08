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
const Page404 = lazy(() => import('@/views/other-pages/404'))
const authPages: RouteObject[] = [
  {
    element: <AuthLayout />,
    children: [
      { path: '/auth/login', element: <Login /> },
      { path: '/auth/register', element: <Register /> },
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
      { path: '/404', element: <Page404 /> },
    ],
  },
]

const otherPages: RouteObject[] = [{ path: '/speler/:id', element: <Speler los /> }]

export const routes: RouteObject[] = [...appPages, ...authPages, ...otherPages]
