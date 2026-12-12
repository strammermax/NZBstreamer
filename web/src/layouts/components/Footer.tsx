import React from 'react'
import { useQuery } from '@tanstack/react-query'
import { appName, basePath, currentYear } from '@/helpers'
import { api } from '@/api/client'

const Footer: React.FC = () => {
  const gezondheid = useQuery({ queryKey: ['gezondheid'], queryFn: api.gezondheid, staleTime: 5 * 60_000, retry: false })
  return (
    <footer className="app-footer">
      <div className="app-footer-content flex-grow-1">
        {appName} &copy; {currentYear}{gezondheid.data?.versie && <span className="ms-2 text-muted">v{gezondheid.data.versie}</span>}
        <a href="#top" className="ms-auto hidden-mobile" aria-label="Naar boven">
          <svg className="sa-icon sa-thick sa-icon-primary">
            <use href={`${basePath}/icons/sprite.svg#arrow-up`}></use>
          </svg>
        </a>
      </div>
    </footer>
  )
}

export default Footer
