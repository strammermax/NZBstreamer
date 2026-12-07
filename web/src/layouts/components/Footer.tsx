import React from 'react'
import { appName, basePath, currentYear } from '@/helpers'

const Footer: React.FC = () => {
  return (
    <footer className="app-footer">
      <div className="app-footer-content flex-grow-1">
        {appName} &copy; {currentYear}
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
