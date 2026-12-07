import { Link } from 'react-router'
import { basePath } from '@/helpers'

const AppLogo = () => {
  return (
    <Link
      to="/"
      aria-label="NZBstreamer, naar Spots"
      className="app-logo flex-shrink-0">
      <span className="d-flex align-items-center gap-2 position-relative text-white" style={{ zIndex: 1 }}>
        <svg className="sa-icon sa-icon-2x" style={{ stroke: 'currentColor' }} aria-hidden="true">
          <use href={`${basePath}/icons/sprite.svg#play-circle`}></use>
        </svg>
        <span className="fw-bold fs-4 logo-naam">NZBstreamer</span>
      </span>

      <div className="logo-backdrop">
        <div className="blobs">
          <svg viewBox="0 0 1200 1200">
            <g className="blob blob-1">
              <path d="M 100 600 q 0 -700, 500 -500 t 500 500 t -500 500 T 100 600 z" />
            </g>
            <g className="blob blob-2">
              <path d="M 100 600 q -50 -400, 500 -500 t 450 550 t -500 500 T 100 600 z" />
            </g>
            <g className="blob blob-3">
              <path d="M 100 600 q 0 -400, 500 -500 t 400 500 t -500 500 T 100 600 z" />
            </g>
            <g className="blob blob-4">
              <path d="M 150 600 q 0 -600, 500 -500 t 500 550 t -500 500 T 150 600 z" />
            </g>
            <g className="blob blob-1 alt">
              <path d="M 150 600 q 0 -600, 500 -500 t 500 550 t -500 500 T 150 600 z" />
            </g>
            <g className="blob blob-2 alt">
              <path d="M 100 600 q 100 -600, 500 -500 t 400 500 t -500 500 T 100 600 z" />
            </g>
            <g className="blob blob-3 alt">
              <path d="M 100 600 q 0 -400, 500 -500 t 400 500 t -500 500 T 100 600 z" />
            </g>
            <g className="blob blob-4 alt">
              <path d="M 150 600 q 0 -600, 500 -500 t 500 550 t -500 500 T 150 600 z" />
            </g>
          </svg>
        </div>
      </div>
    </Link>
  )
}

export default AppLogo
