import { appName, basePath, currentYear } from '../helpers'

const Footer = () => {
  return (
    <footer className="app-footer">
      <div className="app-footer-content flex-grow-1">
        {appName} &copy; {currentYear}
        <a href="#" onClick={e => { e.preventDefault(); window.scrollTo({ top: 0 }) }} className="ms-auto hidden-mobile" aria-label="Terug naar boven">
          <svg className="sa-icon sa-thick sa-icon-primary">
            <use href={`${basePath}/icons/sprite.svg#arrow-up`}></use>
          </svg>
        </a>
      </div>
    </footer>
  )
}

export default Footer
