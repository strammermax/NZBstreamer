import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { HashRouter } from 'react-router'
import App from './App'
import { LayoutProvider } from './sa/context/useLayoutContext'
import './assets/sass/smartapp.scss'
import 'simplebar-react/dist/simplebar.min.css'
import './smartadmin.css'

const client = new QueryClient({ defaultOptions: { queries: { staleTime: 10_000 } } })

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={client}>
      <HashRouter><LayoutProvider><App /></LayoutProvider></HashRouter>
    </QueryClientProvider>
  </StrictMode>,
)
