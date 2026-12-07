import logoLight from '@/assets/img/logo-light.svg'
import BackgroundAnimation from '@/components/BackgroundAnimation'
import { Outlet } from 'react-router'

const AuthLayout = () => {
  return (
    <>
      <nav className="navbar navbar-expand-lg navbar-dark position-fixed w-100 py-3" style={{ zIndex: 1000 }}>
        <div className="container">
          <span className="navbar-brand">
            <img src={logoLight} alt="logo" />
          </span>
        </div>
      </nav>

      <section className="hero-section position-relative overflow-hidden">
        <div className="container" style={{ position: 'relative', zIndex: 1 }}>
          <Outlet />
        </div>
        <BackgroundAnimation />
      </section>
    </>
  )
}

export default AuthLayout
